$ErrorActionPreference='Stop'
Add-Type -Path "$PSScriptRoot/../Runtime/FaceDraft.cs"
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
'FACE_DRAFT_OK'
