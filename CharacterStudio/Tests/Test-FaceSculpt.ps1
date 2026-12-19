$ErrorActionPreference = 'Stop'
Add-Type -Path "$PSScriptRoot/../Runtime/FaceDraft.cs","$PSScriptRoot/../Runtime/FaceSculpt.cs"
$dna=[System.Collections.Generic.Dictionary[string,single]]::new()
foreach ($id in 'noseWidth','nosePosition','nosePronounced','mouthSize','lipsSize','jawsSize','jawsPosition') { $dna[$id]=0.5 }
$face=[CharacterStudio.FaceProfile]::new($dna)
function Test-ShapeGesture([int]$group, [single]$yaw, [int]$side, [single]$dx, [single]$dy, [string]$id) {
    $gesture=[CharacterStudio.FaceSculpt]::new($face,$group,$yaw,$side,1)
    if ($gesture.Drag(2,2,$false)) { throw 'tap' }
    if (!$gesture.Drag($dx,$dy,$false) -or $gesture.Trait.Id -ne $id -or $gesture.Trait.Draft.Value -le 0.5) { throw "axis $id $yaw $side" }
    $normal=$gesture.Trait.Draft.Value
    $gesture.Drag($dx*2,$dy*2,$false) | Out-Null
    $gesture.Finish($false)
    if (!$face.Undo() -or $face.CanUndo -or $gesture.Trait.Draft.Value -ne [single]0.5) { throw 'gesture history' }
    $gesture=[CharacterStudio.FaceSculpt]::new($face,$group,$yaw,$side,1)
    $gesture.Drag($dx,$dy,$true) | Out-Null
    if ($gesture.Trait.Draft.Value -ge $normal) { throw 'shift' }
    $gesture.Finish($true)
    if (!$face.CanRedo -or $face.CanUndo) { throw 'gesture cancel' }
}
foreach ($sign in -1,1) {
    Test-ShapeGesture 4 0 $sign (28*$sign) 2 'noseWidth'
    Test-ShapeGesture 0 0 $sign (28*$sign) 1 'jawsSize'
    Test-ShapeGesture 5 0 $sign (28*$sign) 0 'mouthSize'
    Test-ShapeGesture 4 (90*$sign) $sign (28*$sign) 0 'nosePronounced'
    Test-ShapeGesture 0 (90*$sign) $sign 0 28 'jawsPosition'
    Test-ShapeGesture 5 (90*$sign) $sign 1 28 'lipsSize'
}
Test-ShapeGesture 4 0 1 0 28 'nosePosition'
$g=[CharacterStudio.FaceSculpt]::new($face,4,0,1,1)
if (!$g.Drag(13,9,$false) -or !$g.Drag(10,30,$false) -or $g.Trait.Id -ne 'noseWidth') {throw 'axis lock'}
$g.Finish($true)
$empty=[CharacterStudio.FaceProfile]::new([System.Collections.Generic.Dictionary[string,single]]::new())
$g=[CharacterStudio.FaceSculpt]::new($empty,4,0,1,1)
if ($g.Drag(32,0,$false) -or $empty.CanUndo) {throw 'unavailable'}
$d=$face.Traits[0].Draft
foreach ($value in -100,-7,0,9,100) {
    [CharacterStudio.FaceSculpt]::SetAmount($face,$d,$value)
    if ([CharacterStudio.FaceSculpt]::Amount($d,$d.Value) -ne $value) {throw 'numeric'}
}
'STUDIO_SCULPT_OK axes gestures fine cancel missing'
