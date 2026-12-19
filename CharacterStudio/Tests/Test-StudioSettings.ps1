$ErrorActionPreference='Stop'
Add-Type -Path "$PSScriptRoot/../Runtime/FaceDraft.cs","$PSScriptRoot/../Runtime/StudioLook.cs","$PSScriptRoot/../Runtime/StudioSettings.cs"
$dna=[System.Collections.Generic.Dictionary[string,single]]::new()
foreach ($id in 'mouthSize','headWidth','noseWidth','eyeSize') { $dna[$id]=0.5 }
$a=[CharacterStudio.FaceProfile]::new($dna)
$legacy=[CharacterStudio.StudioLook]::Capture($a,'human','Base')
$legacy.version=1
[CharacterStudio.StudioSettings]::Attach($a)
$b=[CharacterStudio.FaceProfile]::new($dna)
[CharacterStudio.StudioSettings]::Attach($b)
if (($a.All.Id | Sort-Object -Unique).Count -ne $a.All.Count) {throw 'duplicate setting'}
$a.BeginEdit()
$a.Control('leftBrow').Value=.7
$a.Control('freckles').Value=.66
$a.Control('rightIris').Value=1
$a.Control('warmth').Value=.35
$a.EndEdit()
$doc=[CharacterStudio.StudioLook]::Capture($a,'human','Expanded')
if ($doc.version -ne 2 -or !$doc.Apply($b,'human') -or $b.Control('leftBrow').Value -ne [single]0.7 -or $b.Control('rightBrow').Value -ne [single]0.5 -or $b.Control('freckles').Value -ne [single]0.66) {throw 'separate control persistence'}
if (!$legacy.Apply($b,'human') -or $b.Control('leftBrow').Value -ne [single]0.5 -or $b.Control('freckles').Value -ne 0) {throw 'v1 migration'}
if (!$b.Undo() -or $b.Control('freckles').Value -ne [single]0.66) {throw 'undo migration'}
$b.Commit()
$b.Reset()
$b.Cancel()
if ($b.Control('warmth').Value -ne [single]0.35) {throw 'detail cancel'}
$b.BeginEdit()
$b.SetRgb('Hair',0x0311AA)
$b.SetRgb('Hair',0xFF00A2)
$b.EndEdit()
if ($b.Rgb('Hair') -ne 0xFF00A2 -or !$b.Undo() -or $b.Rgb('Hair') -ne -1 -or !$b.Redo()) {throw 'rgb gesture'}
$b.SetRgb('Skin',0)
$b.SetRgb('Eyes',0xFFFFFF)
$b.SetRgb('RightEye',0x112233)
$b.SetRgb('Lips',0x08A1F9)
if ($b.Read('lipPigment') -le 0 -or !$b.Undo() -or $b.Read('lipPigment') -ne 0 -or !$b.Redo()) {throw 'lip activation'}
[CharacterStudio.StudioSettings]::ClearMakeup($b)
if ($b.Read('lipPigment') -ne 0 -or $b.Read('freckles') -ne [single]0.66 -or !$b.Undo() -or $b.Rgb('Lips') -ne 0x08A1F9) {throw 'clear cosmetics'}
$rgb=[CharacterStudio.StudioLook]::Capture($b,'human','All channels')
if (!$rgb.Apply($a,'human') -or $a.Rgb('Skin') -ne 0 -or $a.Rgb('Hair') -ne 0xFF00A2 -or $a.Rgb('Eyes') -ne 0xFFFFFF -or $a.Rgb('RightEye') -ne 0x112233 -or $a.Rgb('Lips') -ne 0x08A1F9) {throw 'rgb file'}
$rgb.hair='#1000000'
if ($rgb.Apply($a,'human')) {throw 'bad hex'}
$b.Reset()
if ($b.Rgb('Skin') -ne -1 -or !$b.Undo() -or $b.Rgb('Skin') -ne 0) {throw 'rgb reset'}
'STUDIO_SETTINGS_OK details asymmetric history v1 v2'
