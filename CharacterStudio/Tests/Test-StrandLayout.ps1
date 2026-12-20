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
Write-Output 'STUDIO_STRANDS_OK disjoint strips, root, tip, winding and flat UV'
