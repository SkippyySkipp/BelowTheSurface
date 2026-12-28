# Replayable against an existing All-suite folder. Read-only apart from the
# optional report. Local assertion coverage is separate from release approval.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Results,
    [hashtable]$LogPaths=@{},
    [string]$Report
)
$ErrorActionPreference='Stop'
$cases=Import-Csv -Delimiter "`t" -Encoding UTF8 -LiteralPath (Join-Path $PSScriptRoot 'LocalCoverage.tsv')
$active=@(1..60)+@(62..180)
$ids=@($cases | ForEach-Object {[int]$_.ID} | Sort-Object -Unique)
if ((Compare-Object $active $ids) -or @($cases | Group-Object Category).Count -ne 18) {
    throw 'The coverage list must account for all 179 active IDs in 18 categories.'
}
$seen=@{}
foreach($row in $cases) {
    if(!$row.Category -or $row.Prefix -notmatch '^(HOME|REEF) OK .{6,}$' -or $seen.ContainsKey($row.Prefix)) {
        throw "Missing or repeated evidence at ID $($row.ID)"
    }
    $seen[$row.Prefix]=$true
}
$endings=@{
    Cleanup='PETREL PASS issues 0'
    Night='PETREL PASS issues 0'
    Districts='PETREL PASS issues 0'
    Journeys='PETREL PASS issues 0'
    Outer='PETREL PASS issues 0'
    Reaches='PETREL PASS issues 0'
    Lantern='PETREL PASS issues 0'
    Whirlpool='PETREL PASS issues 0'
    Seasons='PETREL PASS issues 0'
    Coral='PETREL PASS issues 0'
    Porch='PETREL PASS issues 0'
    Kitchen='PETREL PASS issues 0'
    Exhibit='PETREL PASS issues 0'
    Salvage='PETREL PASS issues 0'
    Voyage='PETREL PASS issues 0'; Restore='PETREL PASS issues 0'
    Collection='COLLECTION PASS issues 0'; Marine='MARINE PASS issues 0'
    Reef='REEF PASS'; Shipwright='PAINT completed 23 hulls, 69 moving exposures and 8 shop pages, issues 0'
}
$lines=@{}
foreach($name in $endings.Keys) {
    $file=if($LogPaths.ContainsKey($name)){$LogPaths[$name]}else{Join-Path $Results "$name.log"}
    $file=(Get-Item -LiteralPath $file).FullName
    $text=[IO.File]::ReadAllLines($file,[Text.Encoding]::UTF8)
    $errors=@($text -cmatch '^(?:[A-Z]+ (?:FAIL|MISS)|Assertion failed|Shader error|.*?error CS\d+|CollisionMeshData|(?:\w+\.)*\w+Exception:)')
    if ($errors.Count -or !($text -ccontains $endings[$name])) {
        throw "Unsuccessful or incomplete $name log. $($errors | Select-Object -First 1)"
    }
    $matchesForSuite=[string[]]@($text -cmatch '^(?:HOME|REEF) OK ')
    [array]::Sort($matchesForSuite,[StringComparer]::Ordinal)
    $lines[$name]=$matchesForSuite
}
$summary=foreach ($group in ($cases | Group-Object Category)) {
    $missing=0
    $features=$group.Group | Group-Object ID
    foreach($item in $features) {
        $ok=$true
        foreach($row in $item.Group) {
            if(!$lines.ContainsKey($row.Suite)){throw "Unknown suite $($row.Suite) for ID $($row.ID)"}
            $index=$lines[$row.Suite]
            # The first line at or after the prefix is the first possible match.
            $i=[array]::BinarySearch($index,$row.Prefix,[StringComparer]::Ordinal)
            # Refits and districts have fixed, numbered labels. Hull 11 must
            # never stand in for hull 1 if an entire test iteration is skipped.
            $found=$i -ge 0
            if(!$found -and $row.Suite -notin 'Night','Districts','Lantern','Journeys','Outer','Reaches') {
                $i=-bnot $i
                $found=$i -lt $index.Length -and $index[$i].StartsWith($row.Prefix,[StringComparison]::Ordinal)
            }
            if(!$found) {
                Write-Warning ("Missing ID {0} in {1} for {2}" -f $row.ID,$row.Suite,$row.Prefix)
                $ok=$false
            }
        }
        if(!$ok){$missing++}
    }
    [pscustomobject]@{Category=$group.Name; Updates=$features.Count; Covered=$features.Count-$missing; Missing=$missing}
}
if($Report) {
    $options=@{}
    if($PSVersionTable.PSVersion.Major -lt 6){$options.NoTypeInformation=$true}
    $summary|Export-Csv -LiteralPath $Report -Delimiter "`t" -Encoding UTF8 @options
}
$summary|Format-Table -AutoSize|Out-Host
if(($summary | Measure-Object Updates -Sum).Sum -ne 179 -or ($summary|Where-Object Missing)) {
    throw 'Incomplete or duplicate category coverage.'
}
Write-Host "COVERAGE PASS 179 active updates in 18 categories, $($cases.Count) local observations. Release review remains separate."
