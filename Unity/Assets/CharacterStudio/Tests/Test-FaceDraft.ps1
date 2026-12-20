$ErrorActionPreference='Stop'
Add-Type -Path "$PSScriptRoot/../Runtime/FaceDraft.cs","$PSScriptRoot/../Runtime/OutfitSet.cs"
$a=[CharacterStudio.FaceDraft]::new(0.45)
$b=[CharacterStudio.FaceDraft]::new(0.7)
$a.Value=2
if ($a.Value -ne $a.Max) { throw 'upper' }
$a.Commit()
$a.Value=-2
if ($a.Value -ne $a.Min) { throw 'lower' }
$a.Reset()
if ($a.Value -ne [float]0.45) { throw 'reset' }
$a.Cancel()
if ($a.Value -ne $a.Max -or $b.Value -ne [float]0.7) { throw 'reopen' }
$a.Value=[float]::NaN
if ($a.Value -ne $a.Max) { throw 'NaN' }
$dna=[System.Collections.Generic.Dictionary[string,single]]::new()
$dna.Add('eyeSize',0.61)
$dna.Add('Happy_DNA',0.5)
$dna.Add('height',0.7)
$face=[CharacterStudio.FaceProfile]::new($dna)
if ($face.Traits.Count -ne 1 -or $face.Traits[0].Id -ne 'eyeSize') { throw 'unsupported or expression' }
$eye=$face.Traits[0].Draft
$eye.Value=0.58
$face.Commit()
$face.Reset()
if ($eye.Value -ne [float]0.61) { throw 'original' }
$face.Cancel()
if ($eye.Value -ne [float]0.58) { throw 'accepted' }
foreach ($invalid in @([float]::NaN, [float]::NegativeInfinity, -0.01, 1.01)) {
    $rejected=$false
    try { [void][CharacterStudio.FaceDraft]::new($invalid) }
    catch [System.ArgumentOutOfRangeException] { $rejected=$true }
    if (!$rejected) { throw 'invalid source' }
}
$face.BeginEdit()
$eye.Value=0.59
$eye.Value=0.63
$eye.Value=0.68
$face.EndEdit()
if (!$face.CanUndo -or !$face.Undo() -or $face.CanUndo -or $eye.Value -ne [float]0.58) { throw 'gesture undo' }
$face.BeginEdit()
$face.EndEdit()
if (!$face.CanRedo -or !$face.Redo() -or $eye.Value -ne [float]0.68) { throw 'no-op lost redo' }
$face.SetTone('Eyes',3)
$face.SetTone('Hair',2)
$face.SetTone('Skin',4)
$face.SetTone('Skin',4)
if (!$face.Undo() -or $face.Tone('Skin') -ne 0 -or $face.Tone('Hair') -ne 2) { throw 'swatch undo' }
$face.SetTone('Skin',6)
if ($face.CanRedo -or $face.Redo()) { throw 'branch kept redo' }
$face.Reset()
if ($eye.Value -ne $eye.Original -or $face.Tone('Eyes') -ne 0 -or $face.Tone('Hair') -ne 0) { throw 'reset all' }
if (!$face.Undo() -or $face.Tone('Eyes') -ne 3 -or $face.Tone('Skin') -ne 6 -or $eye.Value -ne [float]0.68) { throw 'atomic reset' }
$face.Commit()
if ($face.CanUndo -or $face.CanRedo) { throw 'old edit session' }
$other=[CharacterStudio.FaceProfile]::new($dna)
if ($other.Tone('Hair') -ne 0 -or $other.CanUndo) { throw 'crossed profiles' }
$face.Reset()
$face.Cancel()
if ($face.Tone('Hair') -ne 2 -or $face.CanUndo -or $eye.Value -ne [float]0.68) { throw 'accepted appearance' }
foreach ($invalid in @(-1, ([CharacterStudio.FaceProfile]::ToneCount + 1))) {
    $rejected=$false
    try { $face.SetTone('Hair',$invalid) }
    catch [System.ArgumentOutOfRangeException] { $rejected=$true }
    if (!$rejected) { throw 'invalid swatch' }
}
foreach ($step in 1..70) { $other.SetTone('Hair',1+($step%2)) }
$steps=0
while ($other.Undo()) { $steps++ }
if ($steps -ne 64) { throw 'history bound' }
$dna.Add('cheekWidth',0.47)
$dna.Add('cheekPosition',0.61)
$cheeks=[CharacterStudio.FaceProfile]::new($dna)
if ('cheekHeight' -notin $cheeks.Traits.Id -or 'cheekPosition' -in $cheeks.Traits.Id) { throw 'duplicate cheek axis' }
$face.SetTone('Hair',3)
$face.SetTone('Skin',4)
if (!$face.Undo() -or !$face.CanRedo -or !$face.CanUndo) { throw 'history setup' }
$face.BeginEdit()
$eye.Value=.54
$face.SetRgb('Hair',0x0311AA)
if (!$face.CancelEdit() -or $face.CancelEdit() -or $eye.Value -ne [single]0.68 -or
    $face.Tone('Hair') -ne 3 -or !$face.Redo() -or $face.Tone('Skin') -ne 4 -or
    !$face.Undo() -or !$face.Undo() -or $face.CanUndo -or $face.Tone('Hair') -ne 2) {throw 'abort edit history'}
'FACE_DRAFT_OK'
