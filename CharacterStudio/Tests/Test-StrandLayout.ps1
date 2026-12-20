$ErrorActionPreference = 'Stop'
Add-Type -Path "$PSScriptRoot/../Runtime/StrandLayout.cs"
$uv=[single[]]@(0,0, .11,.79, .21,.79, .15,.58, .24,.58, .11,.79, .21,.79, .15,.58, .24,.58)
$indices=[int[]]@(1,2,3, 5,6,7, 7,6,8, 3,2,4)
$values=[CharacterStudio.StrandLayout]::Build($uv,$indices)
function Test-Near([single]$a,[single]$b) { if ([Math]::Abs($a-$b) -gt .001) {throw "expected $b found $a"} }
Test-Near $values[0].Width 0
Test-Near $values[1].Along 0
Test-Near $values[4].Along 1
Test-Near $values[1].Across 0
Test-Near $values[4].Across 1
Test-Near $values[1].Seed $values[4].Seed
if ($values[1].Island -ne 1 -or $values[4].Island -ne 1 -or $values[5].Island -ne 5) {throw 'anchored components'}
if ($values[1].Seed -eq $values[5].Seed) {throw 'Shared atlas should not repeat strands'}
[Array]::Reverse($indices)
$reverse=[CharacterStudio.StrandLayout]::Build($uv,$indices)
foreach($i in 1..8) {
    Test-Near $values[$i].Seed $reverse[$i].Seed
    Test-Near $values[$i].Along $reverse[$i].Along
    Test-Near $values[$i].Across $reverse[$i].Across
}
$flat=[CharacterStudio.StrandLayout]::Build([single[]]@(0,0,0,0,0,0),[int[]]@(0,1,2))
if (![single]::IsFinite($flat[1].Across) -or $flat[0].Width -ne 0) {throw 'Degenerate card'}
function Measure-Wave([single]$cycles) {
    $sign=0
    $crossings=0
    $peak=0
    foreach($n in 0..256) {
        $t=[single]($n/256)
        Test-Near ([CharacterStudio.StrandLayout]::Curl($t,0,$cycles,0.3)) 0
        $wave=[CharacterStudio.StrandLayout]::Curl($t,1,$cycles,0)
        if (![single]::IsFinite($wave) -or [Math]::Abs($wave) -gt 1) {throw 'unbounded displacement'}
        if ($t -le .12) {Test-Near $wave 0}
        $peak=[Math]::Max([double]$peak, [Math]::Abs([double]$wave))
        if ([Math]::Abs($wave) -lt .001) {continue}
        $next=[Math]::Sign($wave)
        if ($sign -ne 0 -and $sign -ne $next) {$crossings++}
        $sign=$next
    }
    if ($peak -lt .9) {throw 'insufficient amplitude'}
    return $crossings
}
Test-Near ([CharacterStudio.StrandLayout]::Curl(0,1,2,0)) 0
Test-Near ([CharacterStudio.StrandLayout]::Curl(.12,1,2,.75)) 0
foreach ($t in 0..32) {
    Test-Near ([CharacterStudio.StrandLayout]::Curl($t/32,.85,1.5,$values[1].Seed)) ([CharacterStudio.StrandLayout]::Curl($t/32,.85,1.5,$values[2].Seed))
}
if ((Measure-Wave 1) -ne 1 -or (Measure-Wave 2) -ne 3) {throw 'frequency does not control wave count'}
function Measure-Limit([int]$rows) {
    $coords=@()
    $tris=@()
    for ($i=0; $i -lt $rows; $i++) {
        $at=$i/($rows-1)
        $coords+=@(0,$at,1,$at)
        if ($i -eq 0) {continue}
        $v=2*$i
        $tris+=@(($v-2),($v-1),$v, ($v-1),$v,($v+1))
    }
    $layout=[CharacterStudio.StrandLayout]::Build([single[]]$coords,[int[]]$tris)
    return [CharacterStudio.StrandLayout]::CycleLimits($layout)[0]
}
if ((Measure-Limit 9) -ne 0 -or (Measure-Limit 10) -lt 1 -or (Measure-Limit 13) -ge 2 -or (Measure-Limit 23) -ne 2.5) {throw 'resolution limit'}
'STUDIO_CURL_OK root straight continuous frequency'
Write-Output 'STUDIO_STRANDS_OK disjoint strips, root, tip, winding and flat UV'
