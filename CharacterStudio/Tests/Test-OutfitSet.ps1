$ErrorActionPreference='Stop'
$r="$PSScriptRoot/../Runtime"
if (!(Test-Path -LiteralPath "$r/OutfitSet.cs")) {throw 'No OutfitSet. A piece can only be transferred to one profile.'}
Add-Type -Path "$r/FaceDraft.cs","$r/StudioSettings.cs","$r/StudioLook.cs","$r/SkinLayers.cs","$r/Outfit.cs","$r/OutfitSet.cs"
function New-Wardrobe {
    $genes=[System.Collections.Generic.Dictionary[string,single]]::new()
    $genes.Add('noseWidth',.5)
    $f=[CharacterStudio.FaceProfile]::new($genes)
    [CharacterStudio.StudioSettings]::Attach($f)
    [CharacterStudio.Outfit]::Attach($f,$false)
    return $f
}
function Select-Style($f,[int]$index) {
    if (![CharacterStudio.OutfitSet]::Select($f,$index) -or [CharacterStudio.OutfitSet]::Active($f) -ne $index) {throw "select $index"}
}
function Get-WardrobeValues($f) {
    $rows=foreach ($set in 0..3) {
        foreach ($slot in 'top','bottom','shoes','wrist','inner') {
            "$set $slot $([CharacterStudio.OutfitSet]::Item($f,$set,$slot)) $([CharacterStudio.OutfitSet]::Rgb($f,$set,$slot))"
        }
    }
    return ($rows -join '|')
}
function Get-TopPlan($f) {return ,([CharacterStudio.OutfitSet]::Preview($f,0,[int[]](1,2),'top'))}
function Assert-Top($f,[int]$i,[int]$item,[int]$rgb,[int]$wrist) {
    if ([CharacterStudio.OutfitSet]::Item($f,$i,'top') -ne $item -or
        [CharacterStudio.OutfitSet]::Rgb($f,$i,'top') -ne $rgb -or
        [CharacterStudio.OutfitSet]::Item($f,$i,'wrist') -ne $wrist) {throw "unexpected outfit $i"}
}
$f=New-Wardrobe
if ([CharacterStudio.OutfitSet]::Select($f,4) -or [CharacterStudio.OutfitSet]::Select($f,-1) -or
    [CharacterStudio.OutfitSet]::Active($f) -ne 0) {throw 'invalid selector'}
foreach ($i in 0..3) {
    Select-Style $f $i
    [CharacterStudio.Outfit]::Set($f,@(2,1,1,0)[$i])
    if ($i -eq 0 -and ![CharacterStudio.Outfit]::Pick($f,'top',3)) {throw 'jacket'}
    $f.SetRgb('Top',@(0x0311AA,0x000000,0xFFFFFF,0xF9D352)[$i])
    $f.SetRgb('Bottom',(0x010000+$i))
    if ([CharacterStudio.Outfit]::Index($f,'top') -ne @(3,1,1,0)[$i]) {throw "active top $i"}
}
Select-Style $f 0
$f.Control('height').Value=.58
$f.Control('restCorners').Value=.62
[void][CharacterStudio.Outfit]::Pick($f,'hairStyle',3)
$f.Commit()
$before=Get-WardrobeValues $f
Assert-Top $f 0 3 0x0311AA 0
Assert-Top $f 1 1 0 2
Assert-Top $f 2 1 0xFFFFFF 2
Assert-Top $f 3 0 0xF9D352 0
$plan=Get-TopPlan $f
if ($plan.Length -ne 2 -or $plan[0].Target -ne 1 -or $plan[1].Target -ne 2 -or
    !$plan[0].RemovesWrist -or !$plan[1].RemovesWrist -or $plan[0].After -ne 3 -or
    $plan[1].AfterRgb -ne 0x0311AA -or $f.CanUndo -or (Get-WardrobeValues $f) -ne $before) {throw 'non-mutating preview'}
foreach ($ids in @(@(1,1),@(1,4),@(-1,2),@(1,0))) {
    $bad=[CharacterStudio.OutfitSet]::Preview($f,0,[int[]]$ids,'top')
    if ($bad.Length -or [CharacterStudio.OutfitSet]::Apply($f,$bad)) {throw "bad target $ids"}
}
if ([CharacterStudio.OutfitSet]::Preview($f,0,[int[]](1,2),'hairStyle').Length -or
    [CharacterStudio.OutfitSet]::Preview($f,4,[int[]](1,2),'top').Length -or
    [CharacterStudio.OutfitSet]::Apply($f,[CharacterStudio.OutfitChange[]]@($plan[0])) -or
    [CharacterStudio.OutfitSet]::Apply($f,[CharacterStudio.OutfitChange[]]@($plan[0],$plan[0])) -or
    [CharacterStudio.OutfitSet]::Apply((New-Wardrobe),$plan) -or $f.CanUndo -or
    (Get-WardrobeValues $f) -ne $before) {throw 'partial plan or wrong owner'}
if (![CharacterStudio.OutfitSet]::Apply($f,$plan) -or [CharacterStudio.OutfitSet]::Apply($f,$plan)) {throw 'apply once'}
foreach($s in 0..2) {Assert-Top $f $s 3 0x0311AA 0}
Assert-Top $f 3 0 0xF9D352 0
foreach($s in 0..3) {
    if ([CharacterStudio.OutfitSet]::Rgb($f,$s,'bottom') -ne 0x010000+$s) {throw "bottom changed $s"}
}
if (!$f.Undo() -or $f.CanUndo -or (Get-WardrobeValues $f) -ne $before -or !$f.Redo() -or !$f.Undo()) {throw 'batch history'}
Select-Style $f 2
if ($f.CanUndo -or !$f.CanRedo -or $f.Rgb('Top') -ne 0xFFFFFF) {throw 'preview in history'}
$stale=Get-TopPlan $f
$f.SetRgb('Top',0x510142)
$rev=Get-WardrobeValues $f
if ([CharacterStudio.OutfitSet]::Apply($f,$stale) -or (Get-WardrobeValues $f) -ne $rev -or
    !$f.Undo() -or $f.CanUndo -or (Get-WardrobeValues $f) -ne $before) {throw 'stale transfer'}
if ($f.Read('restCorners') -ne [single]0.62 -or $f.Read('height') -ne [single]0.58 -or
    [CharacterStudio.Outfit]::Index($f,'hairStyle') -ne 3) {throw 'appearance leaked'}
$doc=[CharacterStudio.StudioLook]::Capture($f,'test','Styles')
$copy=New-Wardrobe
if (!$doc.Apply($copy,'test') -or [CharacterStudio.OutfitSet]::Active($copy) -ne 2 -or
    (Get-WardrobeValues $copy) -ne $before -or $copy.Rgb('Top') -ne 0xFFFFFF) {throw 'v4 outfits'}
$copy.Commit()
$part=$doc.extensions | Where-Object id -CEQ 'outfits'
if (!$part) {throw 'missing v4 group'}
$part.fields=$part.fields[1..($part.fields.Length-1)]
if ($doc.Apply($copy,'test') -or $copy.CanUndo -or (Get-WardrobeValues $copy) -ne $before) {throw 'partial file'}
$doc.version=3
$doc.extensions=@()
if (!$doc.Apply($copy,'test') -or [CharacterStudio.OutfitSet]::Active($copy) -ne 0) {throw 'legacy active'}
Assert-Top $copy 0 3 0x0311AA 0
foreach($i in 1..3) {Assert-Top $copy $i 0 -1 0}
'STUDIO_OUTFIT_SET_OK four preview conflicts atomic stale undo v3 v4'
$probe=New-Wardrobe
[CharacterStudio.Outfit]::Set($probe,1)
if ([CharacterStudio.Outfit]::Pick($probe,'inner',1)) {throw 'incompatible undershirt'}
$probe.Commit()
[void][CharacterStudio.Outfit]::Pick($probe,'top',3)
if ([CharacterStudio.Outfit]::Pick($probe,'inner',1)) {throw 'closed jacket hides the inner garment'}
[void][CharacterStudio.Outfit]::Pick($probe,'top',2)
if (![CharacterStudio.Outfit]::Pick($probe,'inner',1) -or
    ![CharacterStudio.OutfitSet]::SetInnerRgb($probe,0xF6422B) -or [CharacterStudio.OutfitSet]::SetInnerRgb($probe,16777216)) {throw 'inner color'}
$probe.Commit()
Select-Style $probe 1
[CharacterStudio.Outfit]::Set($probe,1)
$probe.Commit()
$blocked=[CharacterStudio.OutfitSet]::Preview($probe,0,[int[]](1,2),'inner')
if (!$blocked[0].Blocked -or [CharacterStudio.OutfitSet]::Apply($probe,$blocked) -or $probe.CanUndo) {throw 'blocked layer'}
$clear=[CharacterStudio.OutfitSet]::Preview($probe,1,[int[]](0),'top')
if (!$clear[0].RemovesInner -or ![CharacterStudio.OutfitSet]::Apply($probe,$clear) -or
    [CharacterStudio.OutfitSet]::Item($probe,0,'inner') -ne 0 -or !$probe.Undo() -or
    [CharacterStudio.OutfitSet]::Rgb($probe,0,'inner') -ne 0xF6422B) {throw 'removing incompatible inner'}
$keep=[CharacterStudio.OutfitSet]::Preview($probe,0,[int[]](1),'wrist','Keep')
if ([CharacterStudio.OutfitSet]::Apply($probe,$keep) -or $probe.CanUndo) {throw 'hold'}
$clear=[CharacterStudio.OutfitSet]::Preview($probe,0,[int[]](1),'wrist','Remove')
if (![CharacterStudio.OutfitSet]::Apply($probe,$clear) -or [CharacterStudio.OutfitSet]::Item($probe,1,'wrist') -ne 0 -or
    !$probe.Undo() -or [CharacterStudio.OutfitSet]::Item($probe,1,'wrist') -ne 2) {throw 'remove'}
$probe.SetRgb('Top',0x886699)
$probe.Commit()
$palette=[CharacterStudio.StudioLook]::Capture($probe,'style','Colors')
Select-Style $probe 2
if (!$palette.Apply($probe,'style',8) -or $probe.Rgb('Top') -ne 0x886699 -or !$probe.Undo() -or $probe.Rgb('Top') -ne -1) {throw 'active palette'}
$doc2=[CharacterStudio.StudioLook]::Capture($probe,'style','Wardrobe')
$fields=($doc2.extensions|Where-Object id -CEQ 'outfits').fields
($fields|Where-Object id -CEQ 'outfit1_top').value=.375
if ($doc2.Apply($probe,'style') -or $probe.CanUndo) {throw 'conflict in hidden outfit'}
'STUDIO_LAYERING_OK inner conflicts keep clear active RGB'
