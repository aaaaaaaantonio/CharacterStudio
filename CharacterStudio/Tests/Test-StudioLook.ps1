$ErrorActionPreference='Stop'
Add-Type -Path "$PSScriptRoot/../Runtime/FaceDraft.cs","$PSScriptRoot/../Runtime/StudioLook.cs","$PSScriptRoot/../Runtime/StudioSettings.cs","$PSScriptRoot/../Runtime/Outfit.cs"
$dna=[System.Collections.Generic.Dictionary[string,single]]::new()
foreach($id in 'mouthSize','headWidth','noseWidth','eyeSize') { $dna[$id]=0.5 }
$a=[CharacterStudio.FaceProfile]::new($dna)
$b=[CharacterStudio.FaceProfile]::new($dna)
$a.Traits[0].Draft.Value=0.61
$a.Traits[2].Draft.Value=0.56
$a.SetTone('Eyes', 4)
$doc=[CharacterStudio.StudioLook]::Capture($a,'human','Пример')
if (!$doc.Apply($b,'human') -or $b.Tone('Eyes') -ne 4 -or $b.Traits[2].Draft.Value -ne [single]0.56) {throw 'capture'}
if (!$b.Undo() -or $b.CanUndo -or $b.Tone('Eyes') -ne 0) {throw 'undo entire look'}
if (!$doc.Apply($b,'human',4) -or $b.Tone('Eyes') -ne 0 -or $b.Traits[0].Draft.Value -ne [single]0.5 -or $b.Traits[2].Draft.Value -ne [single]0.56) {throw 'nose only'}
$b.Cancel()
foreach($bad in 'unknown','duplicate','nan','range','version','missing','model','shade','name') {
    $test=[CharacterStudio.StudioLook]::Capture($a,'human','Пример')
    switch($bad){
        'unknown' { $test.shape[0].id='missing' }
        'duplicate' { $test.shape[0].id=$test.shape[1].id }
        'nan' { $test.shape[2].value=[float]::NaN }
        'range' { $test.shape[1].value=3 }
        'version' { $test.version=9999 }
        'missing' { $test.shape=$null }
        'model' { $test.model='other' }
        'shade' { $test.eyes='missing' }
        'name' { $test.title="bad`nname" }
    }
    if ($test.Apply($b,'human') -or $b.Tone('Eyes') -ne 0 -or $b.CanUndo -or $b.Traits[0].Draft.Value -ne [single]0.5) {throw "load was not atomic $bad"}
}
[array]::Reverse($doc.shape)
if (!$doc.Apply($b,'human') -or $b.Traits[0].Draft.Value -ne [single]0.61) {throw 'unstable ordering'}
# Восстановление зоны включает все анатомические детали, но не одежду и цвета.
$dna['nosePronounced']=.5
$face=[CharacterStudio.FaceProfile]::new($dna)
[CharacterStudio.StudioSettings]::Attach($face)
[CharacterStudio.Outfit]::Attach($face,$false)
$face.Control('bridge').Value=.7
$face.Control('tipLift').Value=.63
$face.Control('nosePronounced').Value=.59
$variant=[CharacterStudio.StudioLook]::Capture($face,'human','A')
$face.Control('bridge').Value=.39
$face.Control('tipLift').Value=.32
$face.Control('nosePronounced').Value=.42
$face.Control('eyeSize').Value=.48
$face.SetRgb('Hair',0x0311AA)
$face.SetRgb('RightEye',0x51AA21)
if (![CharacterStudio.Outfit]::Pick($face,'hairStyle',3)) {throw 'change hair'}
if (!$variant.Apply($face,'human',4) -or $face.Read('bridge') -ne [single]0.7 -or
    $face.Read('tipLift') -ne [single]0.63 -or $face.Read('nosePronounced') -ne [single]0.59) {throw 'restore all nose controls'}
function Test-UnaffectedDetails {
    if ($face.Read('eyeSize') -ne [single]0.48 -or $face.Rgb('Hair') -ne 0x0311AA -or
        $face.Rgb('RightEye') -ne 0x51AA21 -or [CharacterStudio.Outfit]::Index($face,'hairStyle') -ne 3) {throw 'zone leak'}
}
Test-UnaffectedDetails
if (!$face.Undo() -or $face.Read('bridge') -ne [single]0.39 -or $face.Read('tipLift') -ne [single]0.32 -or
    $face.Read('nosePronounced') -ne [single]0.42) {throw 'one undo for nose'}
Test-UnaffectedDetails
if (!$face.Undo() -or [CharacterStudio.Outfit]::Index($face,'hairStyle') -ne 0) {throw 'independent haircut undo'}
'STUDIO_LOOK_OK fields ids partial invalid rollback local nose'
