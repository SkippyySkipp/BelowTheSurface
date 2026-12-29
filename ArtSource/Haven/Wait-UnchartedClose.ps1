function Wait-UnchartedClose([string]$Project,[string]$Log) {
    # Unity can return before a background AssetImportWorker releases the data store.
    $escaped=[regex]::Escape($Project.Replace('\','/').TrimEnd('/'))
    $until=[DateTime]::UtcNow.AddMinutes(4)
    do {
        $busy=Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" |
            Where-Object { ([string]$_.CommandLine).Replace('\','/') -match ('(?i)(?:^|[\s"])'+$escaped+'(?:[/\s"]|$)') }
        if (!$busy) {
            $lock=Join-Path $Project 'Temp/UnityLockfile'
            if (!(Test-Path -LiteralPath $lock)) { return }
            # The Editor occasionally leaves an empty lock after the final
            # import worker has exited. Retain the file inside this QA copy.
            if ($Log -and (Test-Path -LiteralPath $Log) -and
                (Select-String -LiteralPath "$Project/ProjectSettings/ProjectSettings.asset" -Pattern '^  companyName: Uncharted(Isolated|Guest|Player)QA$' -Quiet) -and
                (Select-String -LiteralPath $Log -Pattern '^(Exiting batchmode successfully|PAIR PASS |TITLE DONE .* 0 failed\.|PETREL PASS |FOUNDRY DONE .*issues=0|MERIDIAN PASS |WIRE OK|COMPASS PASS issues 0|-mooringCrew PASS issues 0|-rafters PASS issues 0|HAZE COAST CAPTURED|FAUNA DONE .*weak normals 0|PROOF DONE [0-9]+|REEF PASS|FLEET DONE [0-9]+ checks, 0 failed\.|HELM ART DONE 0 failed|MENUS PASS issues 0|HOUSING PASS issues 0)' -Quiet)) {
                $entry=Get-Item -LiteralPath $lock
                if ($entry.Length -eq 0 -and $entry.LastWriteTimeUtc -le (Get-Item -LiteralPath $Log).LastWriteTimeUtc) {
                    try {
                        $handle=[IO.File]::Open($lock,'Open','ReadWrite','None')
                        $handle.Dispose()
                        Move-Item -LiteralPath $lock -Destination "$Project/Library/Closed-$([guid]::NewGuid().ToString('N')).lock" -ErrorAction Stop
                        return
                    } catch [IO.IOException] { }
                }
            }
        }
        Start-Sleep -Seconds 3
    } while ([DateTime]::UtcNow -lt $until)
    throw "Unity still holds $Project. Check the worker and editor logs."
}
