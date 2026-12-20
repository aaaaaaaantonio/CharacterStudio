$ErrorActionPreference='Stop'
$r="$PSScriptRoot/../Runtime"
Add-Type -Path "$r/FaceDraft.cs","$r/OutfitSet.cs","$r/StudioSettings.cs","$r/StudioLook.cs","$r/SkinLayers.cs","$r/Outfit.cs","$r/FamilyTraits.cs","$r/FaceVariation.cs"
$dna=[System.Collections.Generic.Dictionary[string,single]]::new()
foreach ($id in 'mouthSize','headWidth','noseWidth','eyeSize') { $dna[$id]=0.5 }
function New-TestFace {
    $face=[CharacterStudio.FaceProfile]::new($dna)
    [CharacterStudio.StudioSettings]::Attach($face)
    [CharacterStudio.Outfit]::Attach($face,$false)
    return $face
}
$a=New-TestFace
$b=New-TestFace
$dest=New-TestFace
$a.Control('noseWidth').Value=.7
$b.Control('noseWidth').Value=.32
$a.SetRgb('Skin',0x0312A0)
$a.SetRgb('Lips',0xDB3201)
$a.Control('scar').Value=.88
$a.Control('age').Value=.9
$a.Control('pitch').Value=.9
$a.Control('top').Value=.125
$dest.SetRgb('Lips',0xFF31A1)
$dest.Control('age').Value=.1
$dest.Control('blush').Value=.32
[CharacterStudio.FamilyTraits]::Generate($dest,$a,$b,0.8,42,0)
$x=$dest.Read('noseWidth')
if ($x -le .5 -or $x -gt .73 -or $dest.Rgb('Lips') -ne 0xFF31A1 -or $dest.Read('scar') -ne 0 -or $dest.Read('age') -ne [single]0.1 -or $dest.Read('pitch') -ne 0.5 -or $dest.Read('top') -ne 0) {throw 'inheritance boundary'}
if (!$dest.Undo() -or $dest.Read('noseWidth') -ne 0.5) {throw 'undo'}
[CharacterStudio.FamilyTraits]::Generate($dest,$a,$b,0.8,42,0)
if ($dest.Read('noseWidth') -ne $x) {throw 'repeatability'}
[CharacterStudio.FamilyTraits]::Generate($dest,$a,$null,0.9,43,16)
if ($dest.Read('noseWidth') -ne $x -or $dest.Rgb('Skin') -ne 0x0312A0) {throw 'pins or single source'}
$pins=[CharacterStudio.FaceVariation]::new()
$a.SetRgb('Hair',0x375261)
$a.SetRgb('Eyes',0x2F4858)
$a.Control('leftPupil').Value=.87
$a.Control('rightLid').Value=.64
$a.Control('height').Value=.75
$child=New-TestFace
foreach ($zone in 3,9,12) { $pins.Toggle($zone) }
[CharacterStudio.FamilyTraits]::GeneratePinned($child,$a,$null,1,1,$pins)
if ($child.Read('height') -le .65 -or $child.Rgb('Skin') -ne -1 -or $child.Rgb('Hair') -ne -1 -or $child.Rgb('Eyes') -ne -1) {throw 'independent skin hair eye pins'}
if ($child.Read('leftPupil') -ne .5 -or $child.Read('rightLid') -ne .5) {throw 'eye extensions moved while pinned'}
if (!$child.Undo()) {throw 'undo pinned'}
foreach ($zone in 3,9,12,14) { $pins.Toggle($zone) }
[CharacterStudio.FamilyTraits]::GeneratePinned($child,$a,$null,1,1,$pins)
if ($child.Read('leftPupil') -lt .82 -or $child.Read('rightLid') -lt .59) {throw 'unlocked eyes missing'}
if ($child.Read('height') -ne .5 -or $child.Rgb('Skin') -ne 0x0312A0 -or $child.Rgb('Hair') -ne 0x375261 -or $child.Rgb('Eyes') -ne 0x2F4858) {throw 'independent figure pin'}
[CharacterStudio.FamilyTraits]::Generate($child,$a,$null,1,1,512)
if ($child.Read('height') -ne .5) {throw 'legacy figure pin'}
'STUDIO_FAMILY_OK two one repeatable pins cosmetics excluded'
