$ErrorActionPreference='Stop'
$root="$PSScriptRoot/../Runtime"
Add-Type -Path "$root/FaceDraft.cs","$root/OutfitSet.cs","$root/StudioSettings.cs","$root/StudioLook.cs","$root/SkinLayers.cs","$root/Outfit.cs"
$dna=[System.Collections.Generic.Dictionary[string,single]]::new()
$a=[CharacterStudio.FaceProfile]::new($dna)
[CharacterStudio.StudioSettings]::Attach($a)
[CharacterStudio.Outfit]::Attach($a,$false)
$b=[CharacterStudio.FaceProfile]::new($dna)
[CharacterStudio.StudioSettings]::Attach($b)
[CharacterStudio.Outfit]::Attach($b,$false)
if ([CharacterStudio.Outfit]::Pick($a,'beard',1) -or [CharacterStudio.Outfit]::Pick($a,'shoes',3)) {throw 'slot mismatch'}
if (![CharacterStudio.Outfit]::Pick($a,'hairStyle',3)) {throw 'hair'}
$a.SetRgb('Top',0x1C72AC)
$a.SetRgb('Shoes',0x010000)
$a.Control('height').Value=0.62
[CharacterStudio.Outfit]::Pick($a,'wrist',1) | Out-Null
[CharacterStudio.Outfit]::Set($a,2)
if ([CharacterStudio.Outfit]::Index($a,'top') -ne 2 -or [CharacterStudio.Outfit]::Index($a,'wrist') -ne 0 -or $a.Rgb('Top') -ne -1) {throw 'exclusion'}
if (!$a.Undo() -or $a.Rgb('Top') -ne 0x1C72AC -or [CharacterStudio.Outfit]::Index($a,'wrist') -ne 1 -or [CharacterStudio.Outfit]::Index($a,'hairStyle') -ne 3) {throw 'look undo'}
$doc=[CharacterStudio.StudioLook]::Capture($a,'basis','current')
if (!$doc.Apply($b,'basis') -or $b.Rgb('Shoes') -ne 0x010000 -or $b.Read('height') -ne [single]0.62) {throw 'outfit load'}
[CharacterStudio.Outfit]::Set($b,1)
if (![CharacterStudio.Outfit]::Transfer($a,$b,'top') -or $b.Rgb('Top') -ne 0x1C72AC -or [CharacterStudio.Outfit]::Index($b,'bottom') -ne 1) {throw 'copy'}
if (!$b.Undo() -or $b.Rgb('Top') -ne -1) {throw 'copy undo'}
($doc.shape|Where-Object id -eq 'top').value=.019
if ($doc.Apply($b,'basis')) {throw 'invalid index accepted'}
$a.Control('frontLength').Value=.72
$a.Control('backLength').Value=.99
if (![CharacterStudio.Outfit]::Transfer($a,$b,'hairStyle') -or $b.Read('frontLength') -ne [single]0.72 -or
    $b.Read('backLength') -ne [single]0.99 -or !$b.Undo() -or $b.Read('backLength') -ne .5) {throw 'copy cut and undo'}
$male=[CharacterStudio.FaceProfile]::new($dna)
[CharacterStudio.StudioSettings]::Attach($male)
[CharacterStudio.Outfit]::Attach($male,$true)
$slots=[ordered]@{hairStyle=8;beard=5;top=3;bottom=3;shoes=2}
[void][CharacterStudio.Outfit]::Pick($male,'wrist',1)
foreach ($slot in $slots.Keys) {
    if (![CharacterStudio.Outfit]::Pick($male,$slot,$slots[$slot]) -or [CharacterStudio.Outfit]::Pick($male,$slot,($slots[$slot]+1))) {throw "limit $slot"}
}
if ([CharacterStudio.Outfit]::Key($male,$false) -ne (8+5*16+3*256+3*4096+2*65536) -or
    [CharacterStudio.Outfit]::Index($male,'wrist') -ne 0 -or [CharacterStudio.Outfit]::Pick($male,'wrist',1)) {throw 'extended slots'}
$bad=[CharacterStudio.StudioLook]::Capture($male,'basis','bad')
($bad.shape|Where-Object id -eq 'wrist').value=.125
if ($bad.Apply($male,'basis')) {throw 'jacket incompatible with bracelet'}
'STUDIO_OUTFIT_OK lengths wardrobe transfer exclusion history file'
