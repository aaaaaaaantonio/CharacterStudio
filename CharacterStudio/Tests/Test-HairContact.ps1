$ErrorActionPreference='Stop'
Add-Type -Path "$PSScriptRoot/../Runtime/HairContactMap.cs"
$m=[CharacterStudio.HairContactMap]::new()
function Read-Contact([int]$channel,[int]$x=64,[int]$y=64) { $m.Pixels[($x+128*$y)*4+$channel] }
function Add-Collar([single]$depth) { $m.Triangle(-.11,-.10,$depth, .11,-.10,$depth, 0,.10,$depth) }
$m.Clear()
Add-Collar .08
$m.Triangle(0,.1,-.09, .11,-.10,-.09, -.11,-.10,-.09)
$m.Triangle(-.12,.06,-.12, .12,.06,-.12, 0,.06,.12)
if ([Math]::Abs((Read-Contact 0)-.08) -gt .0001 -or [Math]::Abs((Read-Contact 1)-.09) -gt .0001 -or [Math]::Abs((Read-Contact 2)-.06) -gt .0001) {throw 'both sides of torso and shoulder'}
Add-Collar .118
Add-Collar .06
if ([Math]::Abs((Read-Contact 0)-.118) -gt .0001) {throw 'outermost garment'}
$m.Clear()
$m.Triangle(.5,.2,0, .7,0,0, .5,-.2,0)
$m.Triangle(0,0,0,0,0,0,0,0,0)
if ((Read-Contact 0) -gt -.5 -or (Read-Contact 2) -gt -.5 -or (Read-Contact 1 127) -gt -.5) {throw 'stale or invalid geometry'}
$m.Triangle(-.5,-.4,-.05, .5,-.4,.15, 0,.4,.05)
if ([Math]::Abs((Read-Contact 0)-.0505) -gt .0001) {throw 'clipped sloping triangle'}
$m.Clear()
# Горизонтальная полка капюшона. Сверху и снизу переход должен быть непрерывным.
$m.Triangle(-.08,.015,-.18,.08,.015,-.18,0,.015,-.03)
$m.Drape()
$crest=Read-Contact 1 64 66
if ($crest -lt .17 -or (Read-Contact 1 64 60) -lt .16 -or (Read-Contact 1 64 73) -lt .13) {throw 'drape misses horizontal fabric'}
foreach ($row in 34..92) {
    $gap=[Math]::Abs((Read-Contact 1 64 $row) - (Read-Contact 1 64 ($row+1)))
    if ($gap -gt .0051) {throw 'hair would crease across hood'}
}
if ((Read-Contact 1 64 122) -gt .01) {throw 'cloth repels distant roots'}
$m.Clear()
$m.Drape()
if ((Read-Contact 1) -gt -.5) {throw 'ghost garment'}
# Кончик на короткой длине проходит выше воротника. После удлинения он на уровне плеч.
function Measure-Collar([single]$depth,[single]$length) {
    $m.Clear()
    Add-Collar $depth
    $m.Drape()
    $row=[int][Math]::Round(63.5+(.21-$length)*200)
    return Read-Contact 0 64 $row
}
$short=Measure-Collar .13 .02
$long=Measure-Collar .13 .21
$shirt=Measure-Collar .065 .21
$undo=Measure-Collar .13 .21
if ($short -ge .08 -or [Math]::Abs($long-.13) -gt .001 -or [Math]::Abs($shirt-.065) -gt .001 -or $undo -ne $long) {throw 'length then change collar then undo'}
'STUDIO_COLLAR_OK length jacket shirt undo'
'STUDIO_HAIR_CONTACT_OK drape slope front back shoulders layers clipping clear'
