$ErrorActionPreference='Stop'
$r="$PSScriptRoot/../Runtime"
if (!(Test-Path -LiteralPath "$r/SkinLayers.cs")) {throw 'Missing SkinLayers. No second layer.'}
Add-Type -Path "$r/FaceDraft.cs","$r/OutfitSet.cs","$r/StudioSettings.cs","$r/StudioLook.cs","$r/SkinLayers.cs"
function New-MarkedFace {
    $genes=[System.Collections.Generic.Dictionary[string,single]]::new()
    $genes.Add('noseWidth',.5)
    $f=[CharacterStudio.FaceProfile]::new($genes)
    [CharacterStudio.StudioSettings]::Attach($f)
    return $f
}
function Read-Layer($f,[int]$index) { [CharacterStudio.SkinLayers]::Read($f,$index) }
function Write-Layer($f,[int]$index,[string]$kind,[int]$rgb) {
    [CharacterStudio.SkinLayers]::Set($f,$index,$kind,.46,.61,.53,.42,$rgb,.72,$true,$false)
}
function Save-Marks($f) { [CharacterStudio.StudioLook]::Capture($f,'model','Marks') }
$f=New-MarkedFace
if (!(Write-Layer $f 0 'Diamond' 0x0311AA) -or !(Write-Layer $f 1 'Scar' 0xFFFFFF)) {throw 'two separate layers'}
$f.Commit()
$a=Read-Layer $f 0
$b=Read-Layer $f 1
if ($a.Id -eq $b.Id -or $a.Rgb -ne 0x0311AA -or $b.Rgb -ne 0xFFFFFF) {throw 'stable identifiers and colors'}
if (![CharacterStudio.SkinLayers]::Move($f,0,1) -or !(Read-Layer $f 0).Equals($b) -or !(Read-Layer $f 1).Equals($a)) {throw 'swap'}
if (!$f.Undo() -or $f.CanUndo -or !(Read-Layer $f 0).Equals($a) -or !$f.Redo()) {throw 'atomic move'}
if ([CharacterStudio.SkinLayers]::Move($f,0,4) -or [CharacterStudio.SkinLayers]::Remove($f,-1) -or
    (Write-Layer $f 4 'Diamond' 0) -or (Write-Layer $f 2 'Spot' -1) -or (Write-Layer $f 3 'Spot' 16777216) -or
    [CharacterStudio.SkinLayers]::Set($f,2,'Scar',[single]::NaN,.5,.5,.5,0,.7,$true,$false)) {throw 'invalid input'}
if (![CharacterStudio.SkinLayers]::Remove($f,0) -or (Read-Layer $f 0).Pattern -ne 'Empty' -or
    !(Read-Layer $f 1).Equals($a) -or !$f.Undo() -or !(Read-Layer $f 0).Equals($b)) {throw 'delete one'}
if (!(Write-Layer $f 2 'Spot' 0) -or !(Write-Layer $f 3 'Scar' 0x7F0481)) {throw 'four layers'}
$tones=New-MarkedFace
$restore=New-MarkedFace
foreach($byte in 0..255) {
    $tone=($byte -shl 16) -bor ((255-$byte) -shl 8) -bor $byte
    if (!(Write-Layer $tones 1 'Spot' $tone) -or !(Save-Marks $tones).Apply($restore,'model') -or
        (Read-Layer $restore 1).Rgb -ne $tone) {throw "lost channel $byte"}
}
$other=New-MarkedFace
$doc=Save-Marks $f
if (!$doc.Apply($other,'model')) {throw 'v4 restore'}
foreach($i in 0..3) {if (!(Read-Layer $other $i).Equals((Read-Layer $f $i))) {throw "lost layer $i"}}
$other.Commit()
$variant=New-MarkedFace
$variant.SetRgb('Hair',0x798188)
if (!$doc.Apply($variant,'model',[CharacterStudio.StudioSettings]::Marks) -or $variant.Rgb('Hair') -ne 0x798188) {throw 'local A/B'}
foreach($i in 0..3) {
    if (!(Read-Layer $variant $i).Equals((Read-Layer $f $i)) -or
        [CharacterStudio.SkinLayers]::Read($variant,$i,$true).Pattern -ne 'Empty') {throw 'original and draft'}
}
if (!$variant.Undo() -or (Read-Layer $variant 0).Pattern -ne 'Empty' -or
    !$variant.Redo() -or !(Read-Layer $variant 0).Equals($b)) {throw 'local A/B history'}
$other.Reset()
if ((Read-Layer $other 1).Pattern -ne 'Empty' -or !$other.Undo() -or !(Read-Layer $other 1).Equals($a)) {throw 'reset'}
foreach($fault in 'duplicate','rgb','fraction','adjacent','partial') {
    $bad=Save-Marks $f
    $group=$bad.extensions|Where-Object id -CEQ 'layers'
    if (!$group) {throw 'missing layer group'}
    switch($fault) {
        'duplicate' {($group.fields|Where-Object id -CEQ 'layer0Id').value=($group.fields|Where-Object id -CEQ 'layer1Id').value}
        'rgb' {($group.fields|Where-Object id -CEQ 'layer0Red').value=1.1}
        'fraction' {($group.fields|Where-Object id -CEQ 'layer0Green').value=.5}
        'adjacent' {
            $field=$group.fields|Where-Object id -CEQ 'layer0Green'
            $field.value=[MathF]::BitIncrement($field.value)
        }
        'partial' {$group.fields=$group.fields[1..($group.fields.Length-1)]}
    }
    if ($bad.Apply($other,'model',4) -or $other.CanUndo -or !$other.CanRedo -or !(Read-Layer $other 1).Equals($a)) {throw "invalid layer accepted $fault"}
}
$f.SetRgb('Lips',0xF25756)
[CharacterStudio.StudioSettings]::ClearMakeup($f)
if (!(Read-Layer $f 1).Equals($a) -or $f.Rgb('Lips') -ne -1) {throw 'makeup changed marks'}
$legacy=Save-Marks (New-MarkedFace)
$legacy.extensions=@()
$legacy.version=3
foreach ($field in $legacy.shape) {
    switch($field.id) {
        'decal' {$field.value=.72}
        'decalX' {$field.value=.46}
        'decalY' {$field.value=.61}
        'decalSize' {$field.value=.53}
    }
}
foreach($version in 3,4) {
    $legacy.version=$version
    if (!$legacy.Apply($other,'model')) {throw "v$version single mark"}
    $old=Read-Layer $other 0
    if ($old.Pattern -ne 'Diamond' -or !$old.Visible -or $old.X -ne [single]0.46 -or $old.Y -ne [single]0.61 -or
        $old.Size -ne [single]0.53 -or $old.Opacity -ne [single]0.72 -or $old.Rgb -ne 0 -or $old.Angle -ne .5) {throw "legacy shape $version"}
    if (!(Save-Marks $other).Apply($other,'model')) {throw 'second read'}
    foreach ($i in 1..3) {if ((Read-Layer $other $i).Pattern -ne 'Empty') {throw 'duplicated mark'}}
    if (![CharacterStudio.SkinLayers]::Remove($other,0) -or !(Save-Marks $other).Apply($other,'model') -or
        (Read-Layer $other 0).Pattern -ne 'Empty') {throw 'deleted legacy mark reappeared'}
}
'STUDIO_LAYERS_OK order undo delete invalid id RGB v3 v4 four layers clear makeup'
