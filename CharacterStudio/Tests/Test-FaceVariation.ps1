$ErrorActionPreference='Stop'
Add-Type -Path "$PSScriptRoot/../Runtime/FaceDraft.cs","$PSScriptRoot/../Runtime/OutfitSet.cs","$PSScriptRoot/../Runtime/StudioLook.cs","$PSScriptRoot/../Runtime/SkinLayers.cs","$PSScriptRoot/../Runtime/StudioSettings.cs","$PSScriptRoot/../Runtime/FaceVariation.cs"
$dna=[System.Collections.Generic.Dictionary[string,single]]::new()
foreach($id in 'mouthSize','lipsSize','headWidth','jawsSize','noseWidth','noseSize','eyeSize') { $dna[$id]=0.5 }
$a=[CharacterStudio.FaceProfile]::new($dna)
$b=[CharacterStudio.FaceProfile]::new($dna)
$v=[CharacterStudio.FaceVariation]::new()
$v.Toggle(4)
$v.Toggle(8)
$v.Similar($a,42)
$v.Similar($b,42)
if (($a.Traits.Draft.Value -join ',') -ne ($b.Traits.Draft.Value -join ',')) {throw 'seed'}
foreach ($t in $a.Traits) {
    if (($t.Group -eq 4) -ne ($t.Draft.Original -eq $t.Draft.Value)) {throw 'pin'}
}
if (!$a.Undo() -or $a.CanUndo) {throw 'batch'}
if ($v.Preset($a,4,0)) {throw 'pinned preset'}
$v.Toggle(4)
if (!$v.Preset($a,4,0) -or ($a.Traits|Where-Object Id -eq 'noseWidth').Draft.Value -ge 0.5) {throw 'nose'}
$v.Preset($a,5,2) | Out-Null
if (($a.Traits|Where-Object Id -eq 'lipsSize').Draft.Value -le 0.5 -or $a.Traits[0].Draft.Value -ne [single]0.5) {throw 'lips'}
'STUDIO_VARIATION_OK pins seed parts'
