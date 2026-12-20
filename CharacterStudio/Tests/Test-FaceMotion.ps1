$ErrorActionPreference = 'Stop'
$runtime = Join-Path $PSScriptRoot '../Runtime'
Add-Type -Path "$runtime/FaceMotion.cs"
function Sample-Face([double]$time) {
    return [CharacterStudio.FaceMotion]::Sample($time)
}
$previous = Sample-Face 0
$blinks = 0
$lookLeft = $lookRight = $up = $down = $lift = $warm = $follow = $false
foreach ($i in 1..2400) {
    $s = Sample-Face ($i / 100.0)
    if ($s.Blink -lt 0 -or $s.Blink -gt 1 -or [Math]::Abs($s.Blink - $previous.Blink) -gt .23) { throw "Eyelids $i" }
    if ($s.Blink -gt .99 -and $previous.Blink -le .99) { $blinks++ }
    if ([Math]::Abs($s.Yaw) -gt 18 -or [Math]::Abs($s.Pitch) -gt 8 -or [Math]::Abs($s.Yaw - $previous.Yaw) -gt 3) { throw "Gaze $i" }
    if ($s.Yaw -lt -6) { $lookLeft=$true }
    if ($s.Yaw -gt 6) { $lookRight=$true }
    if ($s.Pitch -lt -2) { $down=$true }
    if ($s.Pitch -gt 2) { $up=$true }
    if ($s.Brow -gt .6) { $lift=$true }
    if ($s.Warmth -gt .55) { $warm=$true }
    if ([Math]::Abs($s.Turn) -gt 3 -or [Math]::Abs($s.Turn - $previous.Turn) -gt .15) { throw "Head speed $i" }
    if ([Math]::Abs($s.Turn) -gt 1.4) { $follow=$true }
    $previous = $s
}
if ($blinks -lt 4 -or $blinks -gt 10 -or !($lookLeft -and $lookRight -and $up -and $down -and $lift -and $warm)) { throw 'Motion coverage' }
if (!$follow) { throw 'Head did not follow gaze' }
if (!(Sample-Face 2.71).Equals((Sample-Face 2.71))) { throw 'Non-deterministic' }
if ((Sample-Face 1.5).Blink -lt .99 -or (Sample-Face 1.8).Blink -ne 0) { throw 'Blink timing' }
if (!(Sample-Face 0).Equals((Sample-Face ([double]::NaN)))) { throw 'Invalid time' }
$extreme = [CharacterStudio.FaceMotion]::new(4.0, [float]::NaN, 70, -2, 3)
if ($extreme.Blink -ne 1 -or $extreme.Yaw -ne 0 -or $extreme.Pitch -gt 12 -or $extreme.Brow -ne 0 -or $extreme.Warmth -ne 1) { throw 'Motion limits' }
foreach ($blink in 0,.5,1) {
    $fixed=[CharacterStudio.FaceMotion]::new($blink,11,-4,.5,.75,8,2,1).FixGaze()
    if ($fixed.Blink -ne $blink -or $fixed.Yaw -or $fixed.Pitch -or $fixed.Nod -or $fixed.Turn -or $fixed.Tilt -or
        $fixed.Warmth -ne .75 -or $fixed.Brow -ne .5) {throw 'fixed eyes must still blink'}
}
Write-Output "FACE_MOTION_OK blinks=$blinks samples=2400 fixed gaze"
