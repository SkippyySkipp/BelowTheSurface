# Run only on two disposable copies of the project, after their initial import.
# The two projects must use distinct QA company names. See VALIDATION.md.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Unity,
    [Parameter(Mandatory)][string]$HostProject,
    [Parameter(Mandatory)][string]$GuestProject,
    [switch]$Fleet,
    [switch]$Tidal,
    [switch]$FirstDive
)
$ErrorActionPreference = 'Stop'
if ($FirstDive -and $Tidal) { throw 'Use one voyage per run.' }
if ($FirstDive -or $Tidal) { $Fleet=$true }
. "$PSScriptRoot/Wait-UnchartedClose.ps1"
$editor = (Get-Item -LiteralPath $Unity).FullName
$work = (Get-Item -LiteralPath $HostProject).FullName
$other = (Get-Item -LiteralPath $GuestProject).FullName
$repository = (Get-Item -LiteralPath "$PSScriptRoot/../..").FullName
$stamp = [Guid]::NewGuid().ToString('N')
$beacon = Join-Path $work "Library/PassagePair-$stamp.ready"
$runtime = 'Assets/BelowTheSurface/Runtime/Multiplayer'
$changes = @()
foreach ($row in @(@($work,'UnchartedIsolatedQA'),@($other,'UnchartedGuestQA'))) {
    $project = $row[0]
    $company = $row[1]
    $configuration = Join-Path $project 'ProjectSettings/ProjectSettings.asset'
    if ($project -eq $repository -or $project.StartsWith("$repository\",[StringComparison]::OrdinalIgnoreCase) -or
        !(Test-Path -LiteralPath "$project/Library/ScriptAssemblies") -or
        (Test-Path -LiteralPath "$project/Temp/UnityLockfile") -or
        !(Select-String -Path $configuration -Quiet -Pattern "^  companyName: $company$")) {
        throw 'Both projects must be imported, closed, disposable copies outside the game repository.'
    }
    if ((Get-FileHash -LiteralPath "$project/Assets/PassagePair.cs").Hash -ne
        (Get-FileHash -LiteralPath "$PSScriptRoot/PassagePair.cs").Hash) {
        throw 'Install the current PassagePair.cs at the root of both scratch Assets folders.'
    }
    if ((Get-FileHash -LiteralPath "$project/Assets/FleetPair.cs").Hash -ne
        (Get-FileHash -LiteralPath "$PSScriptRoot/FleetPair.cs").Hash) {
        throw 'Install the current FleetPair.cs with PassagePair.cs.'
    }
    foreach ($sourcePath in @(
        "$runtime/CoopSession.Redstart.cs",
        "$runtime/CoopSession.HarpReef.cs",
        "$runtime/CoopSession.Server.cs",
        "$runtime/CoopSession.Helm.cs",
        "$runtime/CoopSession.HarborDock.cs",
        "$runtime/CoopSession.Crews.cs",
        "$runtime/CoopMessages.cs",
        "$runtime/CoopSession.cs",
        "$runtime/SteamWorld.cs",
        'Assets/BelowTheSurface/Runtime/Boats/BoatController.cs',
        'Assets/BelowTheSurface/Runtime/Boats/BoatController.Contact.cs',
        'Assets/BelowTheSurface/Runtime/Ocean/ReturnCurrent.cs',
        'Assets/BelowTheSurface/Runtime/Ocean/OffshoreBank.cs',
        'Assets/BelowTheSurface/Runtime/Ocean/OuterIsles.cs',
        'Assets/BelowTheSurface/Runtime/Ocean/Seafloor.Discoveries.cs',
        'Assets/BelowTheSurface/Runtime/Ocean/Seafloor.Shelves.cs',
        'Assets/BelowTheSurface/Runtime/Ocean/Seafloor.cs',
        'Assets/BelowTheSurface/Runtime/Ocean/PassingFleet.cs',
        'Assets/BelowTheSurface/Runtime/Ocean/ShipTeeth.cs',
        'Assets/BelowTheSurface/Resources/DiveSounds/BreakwaterHorn.wav',
        'Assets/BelowTheSurface/Runtime/Boats/BoatPrefab.cs',
        'Assets/BelowTheSurface/Runtime/Boats/BoatPrefab.Helm.cs',
        'Assets/BelowTheSurface/Runtime/Player/BoatTestPlayer.cs',
        'Assets/BelowTheSurface/Runtime/Player/FirstPersonBodyVisuals.cs',
        'Assets/BelowTheSurface/Runtime/Player/FirstPersonBodyVisuals.Motion.cs',
        'Assets/BelowTheSurface/Runtime/Player/DiveInteraction.cs',
        'Assets/BelowTheSurface/Runtime/Player/FirstDive.cs',
        'Assets/BelowTheSurface/Runtime/Player/PassageBuoys.cs',
        'Assets/BelowTheSurface/Runtime/Inventory/FishingProfile.FirstDive.cs',
        "$runtime/CoopSession.Harbor.cs",
        "$runtime/CoopSession.HarborMenu.cs",
        "$runtime/CoopSession.CrewAquarium.cs",
        "$runtime/CoopSession.Weather.cs",
        'Assets/BelowTheSurface/Runtime/Inventory/FishingProfile.Harbor.cs',
        'Assets/BelowTheSurface/Runtime/Inventory/FishingProfile.Lagoon.cs',
        'Assets/BelowTheSurface/Runtime/Inventory/FishingProfile.SignalTable.cs'
    )) {
        if ((Get-FileHash -LiteralPath "$project/$sourcePath").Hash -ne
            (Get-FileHash -LiteralPath "$repository/$sourcePath").Hash) {
            throw "Refresh the crew gameplay files in the isolated project. Stale file $sourcePath"
        }
    }
    $inputs=@('LocalDiveNetwork.cs','CoopSession.Client.cs')
    if ($Tidal) { $inputs+='..\Boats\BoatController.Contact.cs' }
    if ($Fleet) { $inputs+=@('CoopSession.Helm.cs','CoopSession.Server.cs','../Player/BoatTestPlayer.cs') }
    foreach ($name in $inputs) {
        $file = (Get-Item -LiteralPath "$project/$runtime/$name").FullName
        if ((Get-FileHash -LiteralPath $file).Hash -ne (Get-FileHash -LiteralPath "$repository/$runtime/$name").Hash) {
            throw "The source of the disposable copy has changed at $name"
        }
        $source = [IO.File]::ReadAllText($file)
        # Listen on localhost only, bypass UDP discovery, retain the normal
        # framed stream, server and join protocol. Keep a stable guest identity
        # between launches using the regular standalone branch of this method.
        $copy = $source.Replace('listener=new(IPAddress.Any,0)','listener=new(IPAddress.Loopback,0)')
        $copy = $copy.Replace('discovery=new UdpClient(Port)','discovery=new UdpClient(new IPEndPoint(IPAddress.Loopback,0))')
        $copy = $copy -replace '(?<=#if )UNITY_EDITOR(?=\s+// Editor Players may share PlayerPrefs\.)','false'
        # A headless editor has no focused window. Route the fixture's virtual
        # keyboard through the standard input readers in these two copies only.
        if ($Fleet) {
            # A batch Game view cannot lock an OS pointer. Exercise E through
            # DiveInteraction while retaining the menu, role and key checks.
            if ($FirstDive -and $name -like '*BoatTestPlayer.cs') {
                $gate='Cursor.lockState == CursorLockMode.Locked &&\s*cursorLockFrame != Time.frameCount'
                if ($copy -notmatch $gate) { throw 'Missing gameplay cursor check' }
                $copy=$copy -replace $gate,'(Application.isBatchMode || ($0))'
            }
            if ($name -like '*BoatController.Contact.cs') {
                $copy=$copy.Replace('tide.Apply(from,','tide.Apply(global::PassagePair.TideLocation??from,')
            }
            $copy=$copy.Replace('Application.isFocused','(Application.isFocused || Application.isBatchMode)')
            if ($name -eq 'CoopSession.Server.cs') {
                # PublishWorld runs before the host processes the next winch step.
                # Record exactly what was sent rather than sampling later in Update.
                $at='var state=CaptureWorld();'
                if (!$copy.Contains($at)) { throw 'Missing snapshot capture' }
                $copy=$copy.Replace($at,$at+' UnityEngine.Debug.Log(System.FormattableString.Invariant($"CREW STATE {state.snapshotId} {state.boatPoint.x:R} {state.boatPoint.y:R} {state.boatPoint.z:R} {state.driver} {local.Profile.CargoCount} {state.anchorDown:R} {primary.boat.HullTier}"));')
            }
        }
        if ($copy -eq $source) { throw "Expected setup unavailable in $name" }
        $changes += [pscustomobject]@{ File=$file; Original=[IO.File]::ReadAllBytes($file); TestCopy=$copy }
    }
}
function Start-PassageEditor([string]$Directory,[int]$Step) {
    $log = Join-Path $Directory "pair$stamp-$Step.log"
    Write-Host "Passage $Step   $log"
    $arguments = '-projectPath "{0}" -batchmode -force-d3d11 -logFile "{1}" -diveStudy -executeMethod PassagePair.Run -pairPass {2} -pairBeacon "{3}"' -f $Directory,$log,$Step,$beacon
    if ($Fleet) { $arguments += ' -pairFleet -job-worker-count 4' }
    if ($Tidal) { $arguments += ' -pairTidal' }
    if ($FirstDive) { $arguments += ' -firstVoyage' }
    Start-Process -WindowStyle Hidden -PassThru -FilePath $editor -ArgumentList $arguments
}
function Confirm-Passage([string]$Directory,[int]$Step,[Diagnostics.Process]$Process) {
    $log = Join-Path $Directory "pair$stamp-$Step.log"
    # A reconnect launches a fresh editor, just like the initial guest. Do
    # not count package loading or a shader import as time spent in the game.
    if ($Step -ge 2) {
        $bootUntil=[DateTime]::UtcNow.AddMinutes(10)
        while (!$Process.HasExited -and [DateTime]::UtcNow -lt $bootUntil) {
            if ((Test-Path -LiteralPath $log) -and
                (Select-String -LiteralPath $log -Quiet -Pattern "^PAIR $Step loading OceanTest")) { break }
            Start-Sleep -Seconds 1
        }
    }
    $timeout=if ($Fleet) { 1200000 } else { 250000 }
    if (!$Process.WaitForExit($timeout)) { throw "Passage $Step timed out" }
    if ($Process.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -Quiet -Pattern "^PAIR PASS $Step ") -or
        (Select-String -LiteralPath $log -Quiet -Pattern '^PAIR (FAIL|TIMEOUT|DISCONNECTED|SETUP)|^Assertion failed|^Shader error|^CollisionMeshData|^(\w+\.)*\w*Exception:|error CS\d+')) {
        throw "Passage $Step failed. Check $log"
    }
    if ($FirstDive) {
        if (!(Select-String -LiteralPath $log -Pattern "^FLEET STOP $Step PASS" -Quiet)) {
            throw "Missing first dive landing on side $Step"
        }
        Wait-UnchartedClose $Directory $log
        return
    }
    if ($Fleet) {
        $tested=@(Select-String -LiteralPath $log -Pattern "^FLEET PAIR $Step hull=(\d+) PASS")
        if (($tested | ForEach-Object { $_.Matches[0].Groups[1].Value }) -join ',' -ne ((1..18) -join ',')) {
            throw "Incomplete fleet on side $Step in $log"
        }
        Write-Host "Fleet $Step passed $($tested.Count) boats"
        Wait-UnchartedClose $Directory $log
        return
    }
    $required = switch ($Step) {
        0 { 'chart'; 'disconnect' }
        4 { 'chart'; 'sealed' }
        5 { 'clean' }
    }
    foreach ($checkpoint in $required) {
        if (!(Select-String -LiteralPath $log -Quiet -Pattern "^PAIR SIGNAL $Step $checkpoint\s*$")) {
            throw "Missing Signal room check $checkpoint during passage $Step. Check $log"
        }
        Write-Host "Signal room   $Step   $checkpoint"
    }
    if ($Step -eq 4) {
        $observed=@(Select-String -LiteralPath $log -Pattern '^PAIR DOCK ' | ForEach-Object Line)
        $sent=@(Select-String -LiteralPath "$work/pair$stamp-0.log" -Pattern '^PAIR DOCK ' | ForEach-Object Line)
        if ($sent.Count -ne 1 -or $observed.Count -ne 1 -or $sent[0] -cne $observed[0]) {
            throw "The visitor and captain disagree on the shared pier. Compare both PAIR DOCK entries."
        }
        $display=@(Select-String -LiteralPath $log -Pattern '^PAIR TANK ' | ForEach-Object Line)
        $hostDisplay=@(Select-String -LiteralPath "$work/pair$stamp-0.log" -Pattern '^PAIR TANK ' | ForEach-Object Line)
        if ($display.Count -ne 1 -or $hostDisplay.Count -ne 1 -or $display[0] -cne $hostDisplay[0]) {
            throw "The crew aquarium snapshots disagree. Compare both PAIR TANK entries."
        }
        $reef=@(Select-String -LiteralPath $log -Pattern '^PAIR REEF ' | ForEach-Object Line)
        $hostReef=@(Select-String -LiteralPath "$work/pair$stamp-0.log" -Pattern '^PAIR REEF ' | ForEach-Object Line)
        if ($reef.Count -ne 1 -or $hostReef.Count -ne 1 -or $reef[0] -cne $hostReef[0]) {
            throw "The loaned aquarium decorations differ between captain and guest."
        }
    }
    if ($Step -in 0,4) {
        $role=if($Step -eq 0){'host'}else{'guest'}
        if (!(Select-String -LiteralPath $log -Quiet -Pattern "^PAIR MOOR $role$")) {
            throw "Missing guest-controlled docking in $log"
        }
    }
    if ($Step -in 4,5) {
        $marker=if($Step -eq 4){'compass'}else{'offshore'}
        if (!(Select-String -LiteralPath $log -Quiet -Pattern "^PAIR REGATTA $Step $marker$")) {
            throw "Missing lantern regatta checkpoint in $log"
        }
        Write-Host "Lantern regatta   $Step   $marker"
    }
    if ($Step -in 0,1) {
        $side = if ($Step -eq 0) { 'host' } else { 'guest' }
        $arch = @(Select-String -LiteralPath $log -Pattern "^PAIR ARCH $side elapsed=\S+s (?:frames=\d+ peakFrame=\S+ms )?wet=\S+ dry=\S+\s*$")
        $lights = @(Select-String -LiteralPath $log -Pattern "^PAIR LIGHTS $side (start=\S+ crest=\([^)]+\))(?: age=\S+s)?\s*$")
        if ($arch.Count -ne 1 -or $lights.Count -ne 1) {
            throw "Missing or repeated air or migration checkpoint for $side. Check $log"
        }
        if ($Step -eq 1 -and $lights[0].Line -notmatch ' age=\S+s\s*$') {
            throw "The guest did not report a migration arrival time. Check $log"
        }
        if ($Step -eq 0) {
            if (!(Select-String -LiteralPath $log -Quiet -Pattern '^PAIR ARCH host traced and fitted separately\s*$')) {
                throw "Missing independent captain tracing and fitting. Check $log"
            }
            # The guest already exited. Compare the independently reconstructed
            # crest and start time, using only the two editors' test output.
            $guestLog = Join-Path $other "pair$stamp-1.log"
            $route = $lights[0].Matches[0].Groups[1].Value
            if (!(Select-String -LiteralPath $guestLog -Quiet -SimpleMatch -Pattern "PAIR LIGHTS guest $route age=")) {
                throw "The guest and captain observed different migration routes. Compare $log and $guestLog"
            }
        }
        Write-Host $lights[0].Line
        Write-Host $arch[0].Line
    }
    if ($Step -in @(0,5)) {
        $handoff = if ($Step -eq 5) {'carried'} else {'returned'}
        if (!(Select-String -LiteralPath $log -Quiet -Pattern "^PAIR HARP $Step $handoff\s*$")) {
            throw "Missing Harp Reef cleanup check for visit $Step in $log"
        }
        Write-Host "Harp Reef   $Step   $handoff"
    }
    (Select-String -LiteralPath $log -Pattern '^PAIR PASS').Line
    Wait-UnchartedClose $Directory $log
}
function Confirm-FleetMotion([string]$Log,[int]$Seat,[bool]$WithTide) {
    $pattern='^FLEET MOTION (\d+) (\d+) (\d+) turn=(\d+) stopped=(\d+) peak=([\d.]+) slip=([\d.]+) tide=(\d+) stuck=(\d+)$'
    $seen=@{}
    $frames=0
    $flow=0
    foreach ($line in (Select-String -LiteralPath $Log -Pattern '^FLEET MOTION ')) {
        if ($line.Line -cnotmatch $pattern) { throw "Invalid motion capture in $Log at line $($line.LineNumber)" }
        $key="$($Matches[1])-$($Matches[3])"
        if ([int]$Matches[2] -ne $Seat -or $seen.ContainsKey($key)) { throw "Unexpected motion record $key on seat $Seat" }
        # The fastest skiff turns at 96 deg/s. Allow the replica's maximum
        # playout rate (1.12x), wave tilt and a small timing margin.
        if ([int]$Matches[4] -lt 4 -or [int]$Matches[5] -ne 0 -or
            [double]$Matches[6] -gt 120 -or [double]$Matches[7] -gt .1 -or
            ($WithTide -and $Matches[3] -eq '1' -and [int]$Matches[8] -lt 4) -or [int]$Matches[9] -ne 0) {
            throw "Motion regression in $Log at line $($line.LineNumber): $($line.Line)"
        }
        $frames+=[int]$Matches[4]
        $flow+=[int]$Matches[8]
        $seen[$key]=$true
    }
    foreach ($hull in 1..18) {
        foreach ($driver in 1,2) {
            if (!$seen["$hull-$driver"]) { throw "Missing turn for seat $Seat with driver $driver on hull $hull" }
        }
    }
    Write-Host "Seat $Seat passed $frames turning frames and $flow current frames."
}
function Confirm-FleetSnapshots([string]$CaptainLog,[string]$VisitorLog) {
    if (!$FirstDive) {
        Confirm-FleetMotion $CaptainLog 1 $Tidal.IsPresent
        Confirm-FleetMotion $VisitorLog 2 $Tidal.IsPresent
    }
    if ($Tidal) {
        $banks=@(Select-String -LiteralPath $CaptainLog -Pattern '^FLEET BANK ' | ForEach-Object Line)
        $replicas=@(Select-String -LiteralPath $VisitorLog -Pattern '^FLEET BANK ' | ForEach-Object Line)
        $tides=@(Select-String -LiteralPath $CaptainLog -Pattern '^FLEET TIDE ')
        if ($banks.Count -ne 18 -or $replicas.Count -ne 18 -or $tides.Count -ne 18 -or
            (Compare-Object $banks $replicas -SyncWindow 0)) { throw 'Missing currents or mismatched island charts' }
        Write-Host "Both crews charted the same 18 islands and rode the current on all hulls."
    }
    $site=@(Select-String -LiteralPath $CaptainLog -Pattern '^FLEET SITE ' | ForEach-Object Line)
    $copy=@(Select-String -LiteralPath $VisitorLog -Pattern '^FLEET SITE ' | ForEach-Object Line)
    if ($site.Count -ne 1 -or $copy.Count -ne 1 -or $site[0] -cne $copy[0]) {
        throw 'The captain and guest need the same first dive destination.'
    }
    # Compare the same published tick on each side. The guest may skip
    # intermediate snapshots when several arrive in one rendered frame.
    $published=@{}
    foreach ($sample in Select-String -LiteralPath $CaptainLog -Pattern '^CREW STATE ') {
        $state=$sample.Line.Split(' ')
        $published[$state[2]]=$sample.Line
    }
    $matched=0
    $seen=@{}
    foreach ($sample in Select-String -LiteralPath $VisitorLog -Pattern '^CREW STATE ') {
        $state=$sample.Line.Split(' ')
        $tick=$state[2]
        if (!$published.ContainsKey($tick)) { continue }
        # Both use round-trip floats and the invariant culture. Cargo is
        # unchanged during this route. The hull refit arrives separately.
        $sent=$published[$tick].Split(' ')
        if (($sent[3..8] -join ' ') -cne ($state[3..8] -join ' ')) {
            throw "Fleet mismatch at tick $tick. Host $($published[$tick]), guest $($sample.Line)"
        }
        if ($sent[6] -in '1','2' -and $sent[9] -eq $state[9]) { $seen[$sent[9]+'-'+$sent[6]]=$true }
        $matched++
    }
    if ($FirstDive) {
        if (!$seen["1-1"]) { throw 'No shared snapshot of the pilot on the first voyage' }
        Write-Host "First dive synchronized on $matched matching ticks."
        return
    }
    foreach ($hull in 1..18) {
        foreach ($driver in 1,2) {
            if (!$seen["$hull-$driver"]) { throw "No shared snapshot of player $driver steering hull $hull" }
        }
    }
    Write-Host "Fleet synchronized on $matched matching ticks with both drivers on every hull."
}
$captain=$null
$diver=$null
try {
    foreach ($change in $changes) { [IO.File]::WriteAllText($change.File,$change.TestCopy) }
    # Pay the guest editor's import and compilation cost before starting the
    # host clock. No gameplay state is exchanged until normal LAN admission.
    $diver = Start-PassageEditor $other 1
    if ($Fleet) { $captain = Start-PassageEditor $work 0 }
    $firstLog = Join-Path $other "pair$stamp-1.log"
    # Only compilation and first scene setup get this allowance. Once
    # connected, the same passage and movement timeouts still apply.
    $until = (Get-Date).AddMinutes(10)
    $ready = $false
    while (!$diver.HasExited -and (Get-Date) -lt $until) {
        if ((Test-Path -LiteralPath $firstLog) -and
            (Select-String -LiteralPath $firstLog -Quiet -Pattern '^PAIR READY 1\s*$')) {
            $ready = $true
            break
        }
        Start-Sleep -Seconds 1
    }
    if (!$ready) { throw "The first guest editor did not finish preparing. Check $firstLog" }
    if (!$captain) { $captain = Start-PassageEditor $work 0 }
    $until = (Get-Date).AddMinutes(10)
    while (!(Test-Path -LiteralPath $beacon) -and !$captain.HasExited -and (Get-Date) -lt $until) {
        Start-Sleep -Seconds 1
    }
    if (!(Test-Path -LiteralPath $beacon)) { throw 'The isolated host did not open.' }
    Confirm-Passage $other 1 $diver
    if ($Fleet) {
        Confirm-Passage $work 0 $captain
        Confirm-FleetSnapshots "$work/pair$stamp-0.log" "$other/pair$stamp-1.log"
        return
    }
    foreach ($step in 2,3,4,5) {
        if ($captain.HasExited) { throw "The host exited before visit $step" }
        $diver = Start-PassageEditor $other $step
        Confirm-Passage $other $step $diver
    }
    Confirm-Passage $work 0 $captain
}
finally {
    foreach ($process in @($diver,$captain)) {
        if ($process -and !$process.HasExited) { [void]$process.WaitForExit(250000) }
    }
    foreach ($change in $changes) {
        if ([IO.File]::ReadAllText($change.File) -ceq $change.TestCopy) {
            [IO.File]::WriteAllBytes($change.File,$change.Original)
        }
    }
}
