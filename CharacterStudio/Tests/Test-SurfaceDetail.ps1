$ErrorActionPreference='Stop'
Add-Type -Path "$PSScriptRoot/../Runtime/SurfaceDetail.cs"
function Test-Curve([single]$a,[single]$b,[single]$dot,[single]$limit) {
    return [CharacterStudio.SurfaceDetail]::Lift($a,$b,$dot,$limit)
}
if ((Test-Curve 0 0 1 .001) -ne 0 -or (Test-Curve -.002 .002 -.1 .001) -ne 0) { throw 'Flat edge or crease moved' }
$lift=Test-Curve -.002 .003 .95 .001
if ($lift -le 0 -or $lift -ne (Test-Curve -.003 .002 .95 .001)) { throw 'Opposite winding split the edge' }
if ((Test-Curve -.08 .1 .9 .001) -gt [single]0.001 -or (Test-Curve .08 -.1 .9 .001) -lt [single](-0.001)) { throw 'Surface cap' }
$tile=[CharacterStudio.SurfaceDetail]::Pores()
$repeat=[CharacterStudio.SurfaceDetail]::Pores()
$side=[CharacterStudio.SurfaceDetail]::Size
if ($tile.Length -ne $side*$side*4 -or [Convert]::ToBase64String($tile) -cne [Convert]::ToBase64String($repeat)) { throw 'Repeatable packed tile' }
$edge=0; $inside=0; $low=255; $high=0
for ($i=0; $i -lt $side; $i++) {
    for ($j=0; $j -lt $side; $j++) {
        $p=4*($side*$i+$j)
        $low=[Math]::Min($low,[int]$tile[$p])
        $high=[Math]::Max($high,[int]$tile[$p])
        $dx=[Math]::Abs([int]$tile[$p]-$tile[4*($side*$i+(($j+1)%$side))])
        $dy=[Math]::Abs([int]$tile[$p]-$tile[4*($side*(($i+1)%$side)+$j)])
        if ($j -eq $side-1) {$edge+=$dx} else {$inside+=$dx}
        if ($i -eq $side-1) {$edge+=$dy} else {$inside+=$dy}
    }
}
if ($edge*($side-1) -gt 1.5*$inside -or $high-$low -lt 25 -or $low -lt 55 -or $high -gt 190) { throw 'Pore gradient or wrap' }
Write-Output "STUDIO_SURFACE_OK shared edge, crease, cap, $side px seamless detail $low..$high"
