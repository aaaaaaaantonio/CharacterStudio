$ErrorActionPreference = 'Stop'
Add-Type -Path "$PSScriptRoot/../Runtime/HairMotion.cs"
function Test-HairResponse([int]$fps) {
    $s=[CharacterStudio.HairMotion]::new()
    $dt=1.0/$fps
    for ($i=0; $i -lt $fps/5; $i++) { $lag=$s.Step(.65*$dt,$dt,.2) }
    if ($lag -ge -.001) { throw 'tips must trail the turn' }
    $stop=$s.Step(0,$dt,.2)
    if ($stop -le $lag) { throw 'tips should continue moving after the head stops' }
    $peak=0.0
    for ($i=0; $i -lt $fps; $i++) {
        $x=$s.Step(0,$dt,.2)
        $peak=[Math]::Max([double]$x,$peak)
    }
    if ($peak -lt .002 -or [Math]::Abs($x) -gt .0001) {throw 'damped return'}
    $lag
}
$a=Test-HairResponse 30
$b=Test-HairResponse 120
if ([Math]::Abs($a-$b) -gt .00001) {throw 'frame rate dependence'}
$s=[CharacterStudio.HairMotion]::new()
$limited=$s.Step(-1,.03,.025)
if ($limited -gt .02501 -or $limited -lt .02499) {throw 'cap'}
if ($s.Step(0,0,.025) -ne $limited) {throw 'pause'}
if ($s.Step(0,.35,.025) -ne 0 -or $s.Step(0,.016,.025) -ne 0) {throw 'discontinuity'}
if ($s.Step([float]::NaN,.016,.025) -ne 0) {throw 'invalid input'}
if ([CharacterStudio.HairMotion]::Flex(0,.22) -ne 0 -or [CharacterStudio.HairMotion]::Flex(1,0) -ne 0) {throw 'fixed roots'}
$tip=[CharacterStudio.HairMotion]::Flex(1,.22)
$short=[CharacterStudio.HairMotion]::Flex(1,.035)
if ($tip -lt .95 -or $short -ge .15 -or $short -le 0) {throw 'length response'}
$prev=0
foreach ($j in 1..100) {
    $w=[CharacterStudio.HairMotion]::Flex(($j/100),.19)
    if ($w -lt $prev -or $w -gt 1) {throw 'continuous falloff'}
    $prev=$w
}
Write-Output "STUDIO_HAIR_MOTION_OK lag30=$a lag120=$b long=$tip short=$short"
