$ErrorActionPreference='Stop'
Add-Type -Path "$PSScriptRoot/../Runtime/FaceDraft.cs","$PSScriptRoot/../Runtime/StudioLook.cs"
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
'STUDIO_LOOK_OK fields ids partial invalid rollback'
