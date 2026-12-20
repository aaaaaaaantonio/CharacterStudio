$ErrorActionPreference = 'Stop'
$runtime = Join-Path $PSScriptRoot '../Runtime'
Add-Type -Path @("$runtime/FaceMotion.cs", "$runtime/Dialogue.cs", "$runtime/LipSync.cs")
$state = [CharacterStudio.Dialogue]::new()
$idle = [CharacterStudio.FaceMotion]::new(1,0,0,0,0)
$first = $state.Look($idle,1,0.3,2,0.016)
if ($first.Yaw -lt 3 -or $first.Turn -ge $first.Yaw -or $first.Blink -ne 1) {throw 'Eyes must lead the head'}
foreach ($i in 1..90) { $last=$state.Look($idle,1,0.3,2,1.0/60) }
if ([Math]::Abs($last.Yaw+$last.Turn-26.565) -gt .15 -or $last.Pitch -lt 1) { throw 'Target tracking' }
foreach ($i in 1..90) { $last=$state.Look($idle,-1,-1,2,1.0/60) }
if ($last.Yaw -gt -10 -or $last.Nod -gt -2) {throw 'Target switch'}
$held=$state.Look($idle,1,1,1,0)
if (!$held.Equals($last)) {throw 'Paused gaze'}
foreach ($i in 1..90) { $last=$state.Look($idle,0,0,-1,1.0/60) }
if ([Math]::Abs($last.Yaw)+[Math]::Abs($last.Turn) -gt .01) {throw 'Lost target'}
$bad=$state.Look($idle,[float]::NaN,0,1,.03)
if (![float]::IsFinite($bad.Yaw)) { throw 'Invalid gaze' }
$poses=@()
foreach ($mood in [Enum]::GetValues([CharacterStudio.Emotion])) {
    foreach ($i in 1..45) { $e=$state.Express($mood,1,.02) }
    if ($poses -contains $e) { throw "Duplicate emotion $mood" }
    $poses += $e
}
$state.Reset()
$ease=$state.Express('Joy',1,.016)
if ($ease.Corners -le 0 -or $ease.Corners -ge .5) {throw 'Abrupt emotion'}
foreach ($i in 1..60) { $e=$state.Express('Sadness',1,.02) }
if ($e.Corners -gt -.5 -or $e.Inner -lt .2) { throw 'Sadness' }
foreach ($i in 1..60) { $e=$state.Express('Sadness',0,.02) }
if ([Math]::Abs($e.Corners) -gt .001) {throw 'Emotion release'}
$silence = [float[]]::new(800)
$low = [float[]]::new(800)
$high = [float[]]::new(800)
foreach ($i in 0..799) {
    $low[$i]=.15*[Math]::Sin(2*[Math]::PI*350*$i/16000)
    $high[$i]=.15*[Math]::Sin(2*[Math]::PI*2750*$i/16000)
}
$quiet=[CharacterStudio.LipSync]::Analyze($silence,1,16000)
$round=[CharacterStudio.LipSync]::Analyze($low,1,16000)
$wide=[CharacterStudio.LipSync]::Analyze($high,1,16000)
if ($quiet.Open -ne 0 -or $round.Open -lt .3 -or $round.Width -ge 0 -or $wide.Width -le 0) {throw 'PCM analysis'}
$cues=[CharacterStudio.SpeechCue[]]@(
    [CharacterStudio.SpeechCue]::new(.1,'Open'),
    [CharacterStudio.SpeechCue]::new(.35,'Closed'),
    [CharacterStudio.SpeechCue]::new(.5,'Round'),
    [CharacterStudio.SpeechCue]::new(.7,'Rest'))
$track=[CharacterStudio.LipSync]::new($cues)
if ($track.At(0).Open -ne 0 -or $track.At(.22).Open -lt .7 -or $track.At(.41).Contact -ne 1 -or $track.At(.55).Width -gt -.5 -or $track.At(.82).Open -ne 0) { throw 'Viseme track' }
if ($track.At(.35).Open -le 0 -or $track.At(.35).Open -ge $track.At(.2).Open) {throw 'Transition'}
if (!$track.At(.2).Equals($track.At(.2)) -or $track.At([float]::NaN).Open -ne 0) {throw 'Seek'}
foreach ($i in 1..60) { $surprise = $state.Express('Surprise',1,.02) }
if ($track.At(.41).JawOpening($surprise) -ne 0 -or
    $track.At(.55).JawOpening($surprise) -ge $track.At(.22).JawOpening($surprise) -or
    $wide.JawOpening($surprise) -ge $round.JawOpening($surprise) -or
    $wide.JawOpening($surprise) -le $quiet.JawOpening($surprise)) { throw 'Surprise obscures speech' }
[Array]::Reverse($cues)
try { [void][CharacterStudio.LipSync]::new($cues); throw 'Unsorted markers accepted' } catch [ArgumentException] {}
"STUDIO_DIALOGUE_OK expressions=$($poses.Count) gaze idle audio silence timing seek"
$neutral=[CharacterStudio.ExpressionPose]::new()
$rest=[CharacterStudio.RestExpression]::Compose($neutral,.5,.5,.7)
if ($rest.Corners -le 0 -or $rest.Jaw -ne 0 -or $rest.Eyes -ne 0) {throw 'rest smile'}
foreach ($pose in $poses) {
    $same=[CharacterStudio.RestExpression]::Compose($pose,.5,.5,.5)
    if (!$same.Equals($pose)) {throw 'neutral changed emotion'}
    foreach ($limit in -1,0,.7,1,2,[float]::NaN,[float]::PositiveInfinity) {
        $mix=[CharacterStudio.RestExpression]::Compose($pose,$limit,$limit,$limit)
        foreach ($value in $mix.Inner,$mix.Outer,$mix.Furrow,$mix.Eyes,$mix.Corners,$mix.Jaw) {
            if (![float]::IsFinite($value) -or [math]::Abs($value) -gt 1) {throw 'unbounded expression'}
        }
        if ($mix.LidAt(1) -ne 0 -or $mix.LidAt(0) -ne $mix.Eyes -or
            $track.At(.41).JawOpening($mix) -ne 0 -or $mix.Jaw -ne $pose.Jaw) {throw 'blink or contact'}
    }
    foreach ($repeat in 1..10) {
        $fresh=[CharacterStudio.RestExpression]::Compose($neutral,.5,.5,.7)
        if (!$fresh.Equals($rest)) {throw 'rest drift'}
    }
}
'STUDIO_REST_OK neutral blink contact repeat 6 moods'
