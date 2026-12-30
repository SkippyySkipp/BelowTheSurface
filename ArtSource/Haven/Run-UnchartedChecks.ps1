# Windows PowerShell 5.1 or PowerShell 7 on the Unity workstation.
# All writes go to a new folder next to the checkout, never back into the game.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Unity,
    [ValidateSet('Preview','Gameplay','Pair','Standalone','CampaignStudy','Visuals','All')]
    [string]$Suite='Gameplay',
    [string]$Parent,
    [switch]$AllFinishes,
    [switch]$PrepareOnly
)

$ErrorActionPreference='Stop'
if ($AllFinishes -and $Suite -notin 'Gameplay','All') {
    throw 'Use -AllFinishes with the Gameplay or All suite.'
}
$editor=(Get-Item -LiteralPath $Unity).FullName
if ((Split-Path -Leaf $editor) -ne 'Unity.exe') { throw 'Specify the installed Unity editor.' }
$source=(Get-Item -LiteralPath "$PSScriptRoot/../..").FullName
if (!$Parent) { $Parent=Split-Path -Parent $source }
$base=(Get-Item -LiteralPath $Parent).FullName
if ($base -eq $source -or $base.StartsWith("$source\",[StringComparison]::OrdinalIgnoreCase)) {
    throw 'Select a parent directory outside the checkout.'
}
$stamp=[Guid]::NewGuid().ToString('N').Substring(0,10)
$out=Join-Path $base "UnchartedTest-$stamp"
New-Item -ItemType Directory -Path $out | Out-Null
Write-Host "Results in $out"
$results=Join-Path $out 'runs.tsv'
"Start UTC`tDuration seconds`tRun`tExit`tResult" | Set-Content -LiteralPath $results -Encoding UTF8
$fixtureNames=@('OwnershipCheck','HousingCheck','SoundingsCheck','CargoRepairCheck','MarineCheck','HarborCheck','HarborGalleryCheck',
    'CompetitiveCheck','TitleCheck','TideVaultCheck','FieldbookCheck','PaintCheck','PassageBench','PassagePair','FleetPair','FoundryCheck',
    'MeridianActingCheck','MeridianPlaybackCheck','MoonTankCheck','SideCurrentsCheck','StudioProof','ProofCheck','AnimalProof','ModelAudit','MistCheck','PlayerCollisionCheck')
$fixtureNames+=@(Get-ChildItem -LiteralPath $PSScriptRoot -File -Filter '*CrewCheck.cs' | Select-Object -ExpandProperty BaseName)
function New-UnchartedCopy([string]$Name,[string]$Company,[bool]$Tests) {
    $target=Join-Path $out $Name
    New-Item -ItemType Directory -Path $target | Out-Null
    foreach ($folder in 'Assets','Packages','ProjectSettings') {
        $from=Join-Path $source $folder
        $to=Join-Path $target $folder
        & robocopy.exe $from $to /E /XJ /MT:6 /R:1 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "Copy failed at $folder ($LASTEXITCODE)." }
    }
    $path=Join-Path $target 'ProjectSettings/ProjectSettings.asset'
    $text=[IO.File]::ReadAllText($path)
    $pattern='(?m)^  companyName: [^\r\n]*'
    if ([regex]::Matches($text,$pattern).Count -ne 1) { throw 'Unable to isolate the preferences.' }
    [IO.File]::WriteAllText($path,($text -replace $pattern,"  companyName: $Company"),[Text.UTF8Encoding]::new($false))
    if (!$Tests) { return $target }
    $assets=Join-Path $target 'Assets'
    foreach ($name in $fixtureNames) {
        Copy-Item -LiteralPath "$PSScriptRoot/$name.cs" -Destination $assets
    }
    Copy-Item -LiteralPath "$source/ArtSource/LastSignal/DialogueCheck.cs" -Destination $assets
    Copy-Item -LiteralPath "$source/ArtSource/Biomes/GardenSurvey.cs" -Destination $assets
    foreach ($name in 'NetworkCheck','ReefCheck','FleetCheck','HelmArtCheck') {
        Copy-Item -LiteralPath "$source/ArtSource/Fleet/Tests/$name.cs" -Destination $assets
    }
    $compare=(& git -C $source show c702a53:Assets/BelowTheSurface/Runtime/Multiplayer/SteamWorld.cs | Out-String)
    if ($LASTEXITCODE -ne 0 -or $compare -notmatch 'class SteamWorld') { throw 'Missing c702a53 codec fixture.' }
    $compare=$compare.Replace('class SteamWorld','class JimmyWorld').Replace('Encode(CoopState s)','Encode(WorldState s)')
    Set-Content -LiteralPath "$assets/JimmyWorld.cs" -Value $compare -Encoding UTF8
    return $target
}

. "$PSScriptRoot/Wait-UnchartedClose.ps1"

function Invoke-UnchartedCheck([string]$Project,[string]$Name,[string]$Method,[string]$Flags,[string]$Success) {
    $log=Join-Path $out "$Name.log"
    if (!(Select-String -LiteralPath "$Project/ProjectSettings/ProjectSettings.asset" -Quiet -Pattern '^  companyName: Uncharted(Isolated|Guest|Player)QA$')) {
        throw 'Expected an isolated test project.'
    }
    $arguments='-projectPath "{0}" -batchmode -logFile "{1}" -executeMethod {2} {3}' -f $Project,$log,$Method,$Flags
    if ($Method -like '*CoopBuild*') {
        $arguments+=' -nographics'
    } else {
        $arguments+=' -force-d3d11 -screen-width 1600 -screen-height 900 -diveStudy'
    }
    $start=[DateTime]::UtcNow
    Write-Host "Running $Name"
    $task=Start-Process -WindowStyle Hidden -PassThru -FilePath $editor -ArgumentList $arguments
    $task.WaitForExit()
    $seconds=[Math]::Round(([DateTime]::UtcNow-$start).TotalSeconds)
    $ok=$task.ExitCode -eq 0 -and (Test-Path -LiteralPath $log) -and
        (Select-String -LiteralPath $log -Pattern $Success -Quiet) -and
        !(Select-String -LiteralPath $log -Pattern 'error CS\d+|^Shader error|^Only custom filters can be played|^BoxCollider does not support negative|^CollisionMeshData|^HOME MISS|^FOUNDRY FAIL|^TITLE MISS|^Assertion failed|^Pre-baked collision is disabled on |^Build Finished, Result: (Failed|Cancelled)|^Build failed|^(\w+\.)*\w*Exception:' -Quiet)
    $result=if($ok){'PASS'}else{'REVIEW'}
    "$($start.ToString('o'))`t$seconds`t$Name`t$($task.ExitCode)`t$result" | Add-Content -LiteralPath $results -Encoding UTF8
    if (!$ok) { throw "Review $log" }
    Wait-UnchartedClose $Project $log
    Write-Host "$Name passed in $seconds seconds"
}

$preview=$Suite -in 'Preview','All'
$gameplay=$Suite -in 'Gameplay','All'
$pair=$Suite -in 'Pair','All'
$visuals=$Suite -in 'Visuals','All'
$standalone=$Suite -in 'Standalone','All'
$study=$Suite -in 'CampaignStudy','All'
if ($gameplay -or $pair -or $preview -or $visuals) { $work=New-UnchartedCopy 'Captain' 'UnchartedIsolatedQA' $true }
if ($pair -or $visuals) { $guest=New-UnchartedCopy 'Visitor' 'UnchartedGuestQA' $true }
if ($standalone -or $study) { $player=New-UnchartedCopy 'Build' 'UnchartedPlayerQA' $false }
if ($PrepareOnly) {
    Write-Host 'Projects prepared. Unity has not run.'
    return
}
if ($preview) { Invoke-UnchartedCheck $work 'Title' 'TitleCheck.Run' '' '^TITLE DONE \d+ checks, 0 failed\.' }
if ($visuals) {
    New-Item -ItemType Directory -Path "$work/Library" -Force | Out-Null
    Copy-Item -LiteralPath "$PSScriptRoot/PETREL.md" -Destination "$work/Library/PetrelManifest.md"
    Invoke-UnchartedCheck $work 'Studio' 'ProofCheck.Run' '-quit -studio Studio' '^PROOF DONE \d+'
    Invoke-UnchartedCheck $work 'Wildlife' 'AnimalProof.Run' '-quit -fauna Fauna' '^FAUNA DONE \d+ weak normals 0'
    Invoke-UnchartedCheck $guest 'Garden' 'GardenSurvey.Run' '-garden Garden' '^GARDEN PASS'
    Invoke-UnchartedCheck $guest 'Fog' 'MistCheck.Run' '-quit' '^MIST PASS \d+'
    Invoke-UnchartedCheck $guest 'Haze' 'HazeCrewCheck.Run' '-quit -hazeFolder HazeAfter' '^HAZE PASS'
    Invoke-UnchartedCheck $guest 'Coast' 'HazeCrewCheck.Coast' '-quit -hazeFolder HazeCoast' '^HAZE COAST CAPTURED'
}
if ($gameplay) {
    Invoke-UnchartedCheck $work 'SaveRecovery' 'SaveRecoveryCrewCheck.Run' '-quit' '^SAVE RECOVERY PASS'
    Invoke-UnchartedCheck $work 'Recovery' 'RecoveryCrewCheck.Run' '-quit' '^RECOVERY CREW PASS'
    Invoke-UnchartedCheck $work 'CargoRepair' 'CargoRepairCheck.Run' '-settleEditor' '^CARGO PASS'
    Invoke-UnchartedCheck $work 'Soundings' 'HousingCheck.Run' '-settleEditor -quayRoute -soundings' '^SOUNDINGS PASS issues 0'
    Invoke-UnchartedCheck $work 'Booth' 'BelowTheSurface.Editor.MeridianBoothCheck.Run' '-quit' '^MERIDIAN BOOTH PASS'
    Invoke-UnchartedCheck $work 'Acting' 'MeridianActingCheck.Capture' '-quit' '^MERIDIAN ACTING CAPTURE PASS'
    Invoke-UnchartedCheck $work 'Playback' 'MeridianPlaybackCheck.Run' '' '^MERIDIAN PLAYBACK PASS'
    Invoke-UnchartedCheck $work 'ReturnAir' 'ReturnAirCheck.Run' '-quit' '^RETURN AIR PASS'
    Invoke-UnchartedCheck $work 'ShelterCrew' 'HousingCheck.Run' '-settleEditor -shelterCrew' '^-shelterCrew PASS issues 0'
    Invoke-UnchartedCheck $work 'RaftersAndSnow' 'HousingCheck.Run' '-settleEditor -rafters -snowCrew' '^-rafters PASS issues 0'
    Invoke-UnchartedCheck $work 'Compass' 'HousingCheck.Run' '-settleEditor -compass' '^COMPASS PASS issues 0'
    Invoke-UnchartedCheck $work 'Helm' 'HelmArtCheck.Run' '' '^HELM ART DONE 0 failed'
    Invoke-UnchartedCheck $work 'MooringCrew' 'HousingCheck.Run' '-settleEditor -mooringCrew' '^-mooringCrew PASS issues 0'
    Invoke-UnchartedCheck $work 'QuayRoute' 'HousingCheck.Run' '-settleEditor -quayRoute' '^-quayRoute PASS issues 0'
    Invoke-UnchartedCheck $work 'SavedQuayRoute' 'HousingCheck.Run' '-settleEditor -quayRoute -savedQuay' '^-quayRoute PASS issues 0'
    Invoke-UnchartedCheck $work 'LagoonCrew' 'HousingCheck.Run' '-settleEditor -lagoonCrew' '^LAGOON PASS issues 0'
    Invoke-UnchartedCheck $work 'Salvage' 'HousingCheck.Run' '-settleEditor -vault -salvageStudy' '^PETREL PASS issues 0'
    Invoke-UnchartedCheck $work 'Exhibit' 'HousingCheck.Run' '-settleEditor -vault -exhibitStudy' '^PETREL PASS issues 0'
    Invoke-UnchartedCheck $work 'Screening' 'HousingCheck.Run' '-settleEditor -vault -screeningStudy' '^PETREL PASS issues 0'
    Invoke-UnchartedCheck $work 'Kitchen' 'HousingCheck.Run' '-settleEditor -vault -kitchenStudy' '^PETREL PASS issues 0'
    Invoke-UnchartedCheck $work 'Porch' 'HousingCheck.Run' '-settleEditor -vault -porchStudy' '^PETREL PASS issues 0'
    Invoke-UnchartedCheck $work 'Cleanup' 'HousingCheck.Run' '-settleEditor -vault -cleanupStudy -reefVoyage' '^PETREL PASS issues 0'
    Invoke-UnchartedCheck $work 'Night' 'HousingCheck.Run' '-settleEditor -vault -nightStudy -blockedShelf' '^PETREL PASS issues 0'
    Invoke-UnchartedCheck $work 'Districts' 'HousingCheck.Run' '-settleEditor -vault -regionStudy -allDistricts' '^PETREL PASS issues 0'
    Invoke-UnchartedCheck $work 'Journeys' 'HousingCheck.Run' '-settleEditor -vault -journeyStudy' '^PETREL PASS issues 0'
    Invoke-UnchartedCheck $work 'Reaches' 'HousingCheck.Run' '-settleEditor -vault -reachStudy' '^PETREL PASS issues 0'
    Invoke-UnchartedCheck $work 'Outer' 'HousingCheck.Run' '-settleEditor -vault -regionStudy -outerDistricts' '^PETREL PASS issues 0'
    Invoke-UnchartedCheck $work 'Lantern' 'HousingCheck.Run' '-settleEditor -vault -lanternStudy' '^PETREL PASS issues 0'
    Invoke-UnchartedCheck $work 'Whirlpool' 'HousingCheck.Run' '-settleEditor -vault -whirlpoolStudy' '^PETREL PASS issues 0'
    Invoke-UnchartedCheck $work 'Seasons' 'HousingCheck.Run' '-settleEditor -vault -seasonsStudy' '^PETREL PASS issues 0'
    Invoke-UnchartedCheck $work 'Coral' 'HousingCheck.Run' '-settleEditor -vault -coralStudy' '^PETREL PASS issues 0'
    Invoke-UnchartedCheck $work 'Dialogue' 'DialogueCheck.Run' '-quit' '^MERIDIAN PASS \d+'
    Copy-Item -LiteralPath "$PSScriptRoot/PETREL.md" -Destination "$work/Library/PetrelManifest.md"
    Invoke-UnchartedCheck $work 'Art' 'FoundryCheck.Run' '-quit' '^FOUNDRY DONE .*issues=0$'
    Invoke-UnchartedCheck $work 'Network' 'NetworkCheck.Run' '-quit' '^WIRE OK'
    Invoke-UnchartedCheck $work 'Voyage' 'HousingCheck.Run' '-settleEditor -vault -blockedShelf' '^PETREL PASS issues 0'
    if (!(Test-Path -LiteralPath "$work/Library/Vault.receipt")) { throw 'No voyage receipt for the cold restore.' }
    Invoke-UnchartedCheck $work 'Restore' 'HousingCheck.Run' '-settleEditor -restoreVault' '^PETREL PASS issues 0'
    Invoke-UnchartedCheck $work 'Terrain' 'HousingCheck.Run' '-settleEditor -vault -terrainStudy' '^PETREL PASS issues 0'
    $paintFlags='-settleEditor -vault -inlayStudy'
    if ($AllFinishes) { $paintFlags+=' -allFinishes -seaSweep' }
    Invoke-UnchartedCheck $work 'Shipwright' 'HousingCheck.Run' $paintFlags '^PAINT completed 23 hulls, 69 moving exposures and 8 shop pages, issues 0$'
    if ($AllFinishes) {
        $proofs=Join-Path $work 'Library/Shipwright/AllHulls'
        if (!(Test-Path -LiteralPath "$proofs/Catalog.tsv") -or @(Get-ChildItem -LiteralPath $proofs -File -Filter 'H??C??.png').Count -ne 230) {
            throw "Incomplete hull captures at $proofs"
        }
        $trials=Join-Path $work 'Library/Shipwright/SeaTrial.tsv'
        if (!(Test-Path -LiteralPath $trials) -or [IO.File]::ReadAllLines($trials).Length -ne 23001) {
            throw "Incomplete moving trials at $trials"
        }
        Write-Host "23,000 previews in $proofs and 46,000 sampled frames in $trials"
    }
}
if ($Suite -eq 'All') {
    Invoke-UnchartedCheck $work 'Collection' 'HousingCheck.Run' '-settleEditor -collection' '^COLLECTION PASS issues 0'
    Invoke-UnchartedCheck $work 'Marine' 'HousingCheck.Run' '-settleEditor -marine' '^MARINE PASS issues 0'
    Invoke-UnchartedCheck $work 'RestoreMarine' 'HousingCheck.Run' '-settleEditor -restoreMarine' '^RESTORE PASS issues 0'
    Invoke-UnchartedCheck $work 'House' 'HousingCheck.Run' '-settleEditor' '^HOUSING PASS issues 0'
    Invoke-UnchartedCheck $work 'Menus' 'HousingCheck.Run' '-settleEditor -menus' '^MENUS PASS issues 0'
    Invoke-UnchartedCheck $work 'Annex' 'HousingCheck.Run' '-settleEditor -vault -harborStudy' '^PETREL PASS issues 0'
    Invoke-UnchartedCheck $work 'Reef' 'ReefCheck.Run' '' '^REEF PASS'
    Invoke-UnchartedCheck $work 'Harbor' 'HarborCheck.Run' '' '^HARBOR PASS'
    Invoke-UnchartedCheck $work 'Neighbors' 'HousingCheck.Run' '-settleEditor -neighbors' '^NEIGHBORS PASS issues 0'
    $markers=[ordered]@{Run='FLEET';RunCrews='CREWS';RunRejoin='REJOIN'}
    foreach ($test in $markers.Keys) {
        $marker='^'+$markers[$test]+' DONE \d+ checks, 0 failed\.'
        Invoke-UnchartedCheck $work "Fleet$test" "FleetCheck.$test" '' $marker
    }
    & "$PSScriptRoot/Confirm-UnchartedCoverage.ps1" -Results $out -Report "$out/Coverage.tsv"
}
if ($pair) {
    if (!$gameplay) { Invoke-UnchartedCheck $work 'HostImport' 'DialogueCheck.Run' '-quit' '^MERIDIAN PASS \d+' }
    Invoke-UnchartedCheck $guest 'GuestImport' 'DialogueCheck.Run' '-quit' '^MERIDIAN PASS \d+'
    $start=[DateTime]::UtcNow
    $ok=$false
    try {
        & "$PSScriptRoot/Run-PassagePair.ps1" -Unity $editor -HostProject $work -GuestProject $guest
        $ok=$true
    } finally {
        $seconds=[Math]::Round(([DateTime]::UtcNow-$start).TotalSeconds)
        $result=if($ok){"0`tPASS"}else{"1`tREVIEW"}
        "$($start.ToString('o'))`t$seconds`tCrew`t$result" | Add-Content -LiteralPath $results -Encoding UTF8
    }
}
if ($study) {
    Invoke-UnchartedCheck $player 'WindowsCampaignStudy' 'BelowTheSurface.Editor.CoopBuild.WindowsCampaignStudy' '-quit' '^Build Finished, Result: Success'
    $folder=Join-Path $player 'Builds/CampaignStudy'
    if (!(Test-Path -LiteralPath "$folder/Credits.txt") -or
        (Get-Content -LiteralPath "$folder/BelowTheSurface_Data/app.info" -First 1) -cne 'UnchartedPlayerQA') {
        throw 'Expected a separate campaign test build with credits.'
    }
    $log=Join-Path $out 'CampaignProbe.log'
    $start=[DateTime]::UtcNow
    $opts='-batchmode -force-d3d11 -screen-width 1536 -screen-height 864 -campaignProbe -logFile "{0}"' -f $log
    $probe=Start-Process -FilePath "$folder/BelowTheSurface.exe" -WorkingDirectory $folder -ArgumentList $opts -WindowStyle Hidden -PassThru
    if (!$probe.WaitForExit(180000)) {
        if (!$probe.HasExited) { $probe.Kill() }
        throw "Campaign probe timed out. Review $log"
    }
    $seconds=[Math]::Round(([DateTime]::UtcNow-$start).TotalSeconds)
    $ok=$probe.ExitCode -eq 0 -and (Test-Path -LiteralPath $log) -and
        (Select-String -LiteralPath $log -Quiet -Pattern '^CAMPAIGN STUDY PASS 10 campaigns and 10 trials$') -and
        !(Select-String -LiteralPath $log -Quiet -Pattern '^Shader error|^CollisionMeshData|^Assertion failed|^(\w+\.)*\w*Exception:')
    $result=if($ok){'PASS'}else{'REVIEW'}
    "$($start.ToString('o'))`t$seconds`tCampaignProbe`t$($probe.ExitCode)`t$result" | Add-Content -LiteralPath $results -Encoding UTF8
    if (!$ok) { throw "Review $log" }
}
if ($standalone) {
    foreach ($job in 'WindowsClient','LinuxServer') {
        Invoke-UnchartedCheck $player $job "BelowTheSurface.Editor.CoopBuild.$job" '-quit' '^Build Finished, Result: Success\.?$|Build completed with a result of .Succeeded.|^Build succeeded'
        $output=if($job -eq 'WindowsClient'){'Builds/CoopClient/BelowTheSurface.exe'}else{'CoopHost/Build/BelowTheSurfaceServer'}
        if (!(Test-Path -LiteralPath "$player/$output") -or !(Test-Path -LiteralPath (Join-Path (Split-Path "$player/$output") 'Credits.txt'))) {
            throw "Missing artifact or credits for $job."
        }
    }
}
if ($visuals) {
    Invoke-UnchartedCheck $guest 'CollisionBuild' 'PlayerCollisionCheck.Build' '-quit' '^Build Finished, Result: Success'
    $pier=[guid]::NewGuid().ToString("N")
    $start=[DateTime]::UtcNow
    foreach ($case in 'CollisionPlayer','PierRestore') {
        $log=Join-Path $out "$case.log"
        $read=$case -eq 'PierRestore'
        $opts='-batchmode -nographics -pierTest {0} -logFile "{1}"' -f $pier,$log
        if($read){$opts+=' -pierRestore'}
        $test=Start-Process -FilePath "$guest/Builds/Collision/Check.exe" -ArgumentList $opts -WindowStyle Hidden -PassThru
        if (!$test.WaitForExit(120000)) { throw "Timed out waiting for $case. Check $log" }
        $seconds=[Math]::Round(([DateTime]::UtcNow-$start).TotalSeconds)
        $expected=if($read){@("^PIER LOAD $pier$","^PIER AQUARIUM $pier$")}else{@('^PIER INPUT confirm$',"^PIER SAVE $pier$",'^COLLISION PASS 21$','^PIER DISPLAY PASS 2$','^SITE PASS 24$')}
        $ok=$test.ExitCode -eq 0 -and (Select-String -LiteralPath $log -Quiet -Pattern '^PIER BOOT$') -and
            !(Select-String -LiteralPath $log -Pattern 'CollisionMeshData|^Assertion failed|^(\w+\.)*\w*Exception:' -Quiet)
        foreach($marker in $expected){$ok=$ok -and (Select-String -LiteralPath $log -Quiet -Pattern $marker)}
        $result=if($ok){'PASS'}else{'REVIEW'}
        "$($start.ToString('o'))`t$seconds`t$case`t$($test.ExitCode)`t$result" | Add-Content -LiteralPath $results -Encoding UTF8
        if (!$ok) { throw "Review $log" }
        $start=[DateTime]::UtcNow
    }
}
Write-Host "Complete. Review $results"
