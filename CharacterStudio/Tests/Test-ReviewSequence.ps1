$ErrorActionPreference='Stop'
$r="$PSScriptRoot/../Runtime"
if (!(Test-Path -LiteralPath "$r/ReviewSequence.cs")) {throw 'No shared sequence for portrait and body.'}
Add-Type -Path "$r/ReviewSequence.cs","$r/FaceDraft.cs","$r/StudioSettings.cs","$r/StudioLook.cs","$r/OutfitSet.cs","$r/Outfit.cs","$r/SkinLayers.cs"
$times=[single[]](0,1.18,1.87,3,4.83,6,6.6,7.85,9.1,10.35,11.6)
$names='Rest','Glance','Blink','Smile','Speech','Return','Standing','Walk','Squat','Seat','Reach'
if ([CharacterStudio.ReviewSequence]::Count -ne $times.Length) {throw 'moments'}
for($i=0;$i -lt $times.Length;$i++) {
    $a=[CharacterStudio.ReviewSequence]::At($i)
    $b=[CharacterStudio.ReviewSequence]::At($i)
    if (!$a.Equals($b) -or $a.Seconds -ne $times[$i] -or $a.Pose.ToString() -ne $names[$i] -or
        $a.Figure -ne ($i -ge 6) -or [CharacterStudio.ReviewSequence]::IndexAt($a.Seconds) -ne $i -or
        $a.Zoom -le 0 -or $a.Light.ToString() -ne 'Neutral') {throw "moment $i"}
}
foreach($index in -1,11,2147483647) {
    $failed=$false
    try { [void][CharacterStudio.ReviewSequence]::At($index) } catch [ArgumentOutOfRangeException] { $failed=$true }
    if (!$failed) {throw 'invalid index accepted'}
}
$genes=[System.Collections.Generic.Dictionary[string,single]]::new()
$genes.Add('noseWidth',.5)
$profile=[CharacterStudio.FaceProfile]::new($genes)
[CharacterStudio.StudioSettings]::Attach($profile)
[CharacterStudio.Outfit]::Attach($profile,$false)
$saveA=[CharacterStudio.StudioLook]::Capture($profile,'actor','A')
[CharacterStudio.Outfit]::Set($profile,2)
$saveB=[CharacterStudio.StudioLook]::Capture($profile,'actor','B')
$before=ConvertTo-Json -InputObject @($saveA,$saveB) -Depth 9 -Compress
$view=[CharacterStudio.ReviewSequence]::new()
$view.Seek(3)
$view.Playing=$true
$view.Advance(.1)
$view.Playing=$false
$time=$view.Seconds
$view.Advance(1)
if ($view.Seconds -ne $time -or $time -le 3) {throw 'pause'}
if (!$view.Request(0,$saveA,'actor')) {throw 'A'}
$a=$view.Revision
if ($view.Request(1,$null,'actor') -or $view.Request(1,$saveB,'other') -or
    $view.Revision -ne $a -or $view.Source -ne 0) {throw 'missing or incompatible B'}
if (!$view.Request(1,$saveB,'actor')) {throw 'B'}
$b=$view.Revision
$view.Playing=$true
$view.Advance(.4)
if (!$view.Pending -or $view.Seconds -ne $time -or $view.Resolve($a,$true) -or $view.Resolve($b,$false)) {throw 'delayed'}
if (!$view.Request(0,$saveA,'actor') -or $view.Resolve($b,$true) -or !$view.Resolve($view.Revision,$true) -or
    $view.Seconds -ne $time -or $view.Source -ne 0 -or $view.Pending) {throw 'A-B-A'}
$view.Jump(9)
$view.Step(-1)
if ($view.Index -ne 8 -or $view.Playing) {throw 'back'}
$view.Step(1)
if ($view.Index -ne 9) {throw 'forward'}
$view.Repeat()
$view.Advance(7)
if ($view.Index -ne 9 -or !$view.Playing -or !$view.Looping) {throw 'repeat one segment'}
$view.Jump(10)
$view.Playing=$true
$view.Advance(3)
if ($view.Playing -or $view.Looping -or $view.Seconds -ne [CharacterStudio.ReviewSequence]::Duration) {throw 'stop at end'}
if ((ConvertTo-Json -InputObject @($saveA,$saveB) -Depth 9 -Compress) -cne $before -or
    !($profile.Undo()) -or $profile.CanUndo) {throw 'observer modified history or snapshots'}
'CS19_SEQUENCE_OK moments=11 AB A pause repeat delayed missing mismatched read-only'
