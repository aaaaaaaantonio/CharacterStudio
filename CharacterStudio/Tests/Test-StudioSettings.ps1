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
if ($doc.version -ne 3 -or !$doc.Apply($b,'human') -or $b.Control('leftBrow').Value -ne [single]0.7 -or $b.Control('rightBrow').Value -ne [single]0.5 -or $b.Control('freckles').Value -ne [single]0.66) {throw 'separate control persistence'}
if (!$legacy.Apply($b,'human') -or $b.Control('leftBrow').Value -ne [single]0.5 -or $b.Control('freckles').Value -ne 0) {throw 'v1 migration'}
if (!$b.Undo() -or $b.Control('freckles').Value -ne [single]0.66) {throw 'undo migration'}
$lengths='hairLength','frontLength','sideLength','backLength'
$a.BeginEdit()
foreach ($id in $lengths) { $a.Control($id).Value=.85 }
$a.EndEdit()
$long=[CharacterStudio.StudioLook]::Capture($a,'human','Long')
if (!$long.Apply($b,'human') -or !$a.Undo() -or $a.Read('frontLength') -ne .5) {throw 'length gesture'}
foreach ($id in $lengths) { if ($b.Read($id) -ne [single]0.85) {throw "length lost $id"} }
$long.shape=@($long.shape | Where-Object id -NotIn $lengths)
if ($long.Apply($b,'human')) {throw 'incomplete v3'}
$long.version=2
if (!$long.Apply($b,'human') -or $b.Read('hairLength') -ne .5 -or $b.Read('freckles') -ne [single]0.66) {throw 'v2 migration'}
if (!$b.Undo() -or $b.Read('backLength') -ne [single]0.85) { throw 'migration undo' }
$long.shape[0].id='sideLength'
if ($long.Apply($b,'human') -or $b.Read('backLength') -ne [single]0.85) { throw 'corrupt v2' }
if (!$b.Undo()) {throw 'restore standard lengths'}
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
$a.Control('noseWidth').Value=.7
$a.Control('tipLift').Value=.94
$a.Control('bridge').Value=.82
$a.Control('lipBow').Value=.21
$nose=[CharacterStudio.StudioLook]::Capture($a,'human','Nose')
if (!$nose.Apply($b,'human',4) -or $b.Read('noseWidth') -ne [single]0.7 -or $b.Read('tipLift') -ne [single]0.94 -or $b.Read('bridge') -ne [single]0.82 -or $b.Read('lipBow') -ne [single]0.5) {throw 'incomplete nose'}
if (!$b.Undo() -or $b.Read('tipLift') -ne [single]0.5) {throw 'partial undo'}
$b.BeginEdit()
$i=0
foreach ($channel in [Enum]::GetValues([CharacterStudio.ToneChannel])) {
    $b.SetRgb($channel, (0x220719 * $i++ + 0x020113) -band 0xffffff)
}
$b.EndEdit()
$all=[CharacterStudio.StudioLook]::Capture($b,'human','All RGB')
if (!$all.Apply($a,'human') -or $i -ne 14) {throw 'full RGB file'}
foreach ($channel in [Enum]::GetValues([CharacterStudio.ToneChannel])) {
    if ($b.Rgb($channel) -ne $a.Rgb($channel)) {throw "RGB mismatch $channel"}
}
if (!$b.Undo() -or $b.Rgb('Top') -ne -1 -or $b.Rgb('Skin') -ne 0) {throw 'full RGB undo'}
$bad=$false
try { $a.SetRgb('Hair',0x1000000) } catch { $bad=$true }
if (!$bad) {throw 'accepted invalid RGB'}
'STUDIO_SETTINGS_OK details asymmetric history v1 v2 v3 lengths 14xRGB'
