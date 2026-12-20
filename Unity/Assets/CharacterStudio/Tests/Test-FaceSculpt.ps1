$ErrorActionPreference = 'Stop'
Add-Type -Path "$PSScriptRoot/../Runtime/FaceDraft.cs","$PSScriptRoot/../Runtime/OutfitSet.cs","$PSScriptRoot/../Runtime/FaceSculpt.cs"
$dna=[System.Collections.Generic.Dictionary[string,single]]::new()
foreach ($id in 'noseWidth','nosePosition','nosePronounced','mouthSize','lipsSize','jawsSize','jawsPosition',
    'chinSize','chinPosition','chinPronounced','cheekPosition','cheekWidth','cheekPronounced','eyeSpacing','EyePosition',
    'foreheadPosition','foreheadSize','earsSize','earsPosition','earsYaw') { $dna[$id]=0.5 }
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
Test-ShapeGesture 1 0 1 28 0 'chinSize'
foreach ($sign in -1,1) {
    foreach ($front in 0,(54*$sign)) {
        Test-ShapeGesture 1 $front $sign (28*$sign) 2 'chinSize'
        Test-ShapeGesture 2 $front $sign (28*$sign) 2 'cheekWidth'
        Test-ShapeGesture 3 $front $sign (28*$sign) 2 'eyeSpacing'
        Test-ShapeGesture 7 $front $sign (28*$sign) 2 'earsSize'
    }
    foreach ($sideView in (55*$sign),(90*$sign)) {
        Test-ShapeGesture 1 $sideView (-$sign) (28*$sign) 1 'chinPronounced'
        Test-ShapeGesture 2 $sideView (-$sign) (28*$sign) 1 'cheekPronounced'
        Test-ShapeGesture 6 $sideView (-$sign) (28*$sign) 1 'foreheadSize'
        Test-ShapeGesture 7 $sideView (-$sign) (28*$sign) 1 'earsYaw'
    }
    foreach ($yaw in (54*$sign),(55*$sign)) {
        Test-ShapeGesture 1 $yaw $sign 1 28 'chinPosition'
        Test-ShapeGesture 2 $yaw $sign 1 28 'cheekHeight'
        Test-ShapeGesture 3 $yaw $sign 1 28 'EyePosition'
        Test-ShapeGesture 6 $yaw $sign 1 28 'foreheadPosition'
        Test-ShapeGesture 7 $yaw $sign 1 28 'earsPosition'
    }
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
foreach($group in 0,3,5,6,8) {
    $angle=if($group -eq 6){0}else{90}
    $g=[CharacterStudio.FaceSculpt]::new($face,$group,$angle,1,1)
    if($g.Drag(25,1,$false) -or $g.Trait -or $face.CanUndo){throw "unavailable direction $group"}
    $g.Finish($false)
}
$g=[CharacterStudio.FaceSculpt]::new($face,1,0,1,1)
if($g.Drag(4,0,$false) -or $g.Drag([float]::NaN,0,$false)){throw 'invalid start'}
if(!$g.Drag(15,0,$false)){throw 'no capture'}
$start=$g.Trait.Draft.Value
if(!$g.Drag(15,350,$true) -or $g.Trait.Draft.Value -ne $start){throw 'axis or precision jump'}
if(!$g.Drag(35,400,$true) -or [math]::Abs(($g.Trait.Draft.Value-$start)/($start-.5)-4/15) -gt .0001){throw 'precision delta'}
$g.Finish($true)
if($g.Drag(50,9,$false) -or $face.CanUndo -or !$face.CanRedo -or $face.Read('chinSize') -ne .5){throw 'cancelled capture'}
$d=$face.Traits[0].Draft
foreach ($value in -100,-7,0,9,100) {
    [CharacterStudio.FaceSculpt]::SetAmount($face,$d,$value)
    if ([CharacterStudio.FaceSculpt]::Amount($d,$d.Value) -ne $value) {throw 'numeric'}
}
'STUDIO_SCULPT_OK axes gestures fine cancel missing'
