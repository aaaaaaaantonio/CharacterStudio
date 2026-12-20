$ErrorActionPreference='Stop'
Add-Type -Path "$PSScriptRoot/../Runtime/FaceDraft.cs","$PSScriptRoot/../Runtime/OutfitSet.cs","$PSScriptRoot/../Runtime/StudioLook.cs","$PSScriptRoot/../Runtime/SkinLayers.cs","$PSScriptRoot/../Runtime/StudioSettings.cs","$PSScriptRoot/../Runtime/Outfit.cs"
$dna=[System.Collections.Generic.Dictionary[string,single]]::new()
foreach($id in 'mouthSize','headWidth','noseWidth','eyeSize') { $dna[$id]=0.5 }
$a=[Forma.FaceProfile]::new($dna)
$b=[Forma.FaceProfile]::new($dna)
$a.Traits[0].Draft.Value=0.61
$a.Traits[2].Draft.Value=0.56
$a.SetTone('Eyes', 4)
$doc=[Forma.StudioLook]::Capture($a,'human','Пример')
if (!$doc.Apply($b,'human') -or $b.Tone('Eyes') -ne 4 -or $b.Traits[2].Draft.Value -ne [single]0.56) {throw 'capture'}
if (!$b.Undo() -or $b.CanUndo -or $b.Tone('Eyes') -ne 0) {throw 'undo entire look'}
if (!$doc.Apply($b,'human',4) -or $b.Tone('Eyes') -ne 0 -or $b.Traits[0].Draft.Value -ne [single]0.5 -or $b.Traits[2].Draft.Value -ne [single]0.56) {throw 'nose only'}
$b.Cancel()
foreach($bad in 'unknown','duplicate','nan','range','version','missing','model','shade','name') {
    $test=[Forma.StudioLook]::Capture($a,'human','Пример')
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
$face=[Forma.FaceProfile]::new($dna)
[Forma.StudioSettings]::Attach($face)
[Forma.Outfit]::Attach($face,$false)
$face.Control('bridge').Value=.7
$face.Control('tipLift').Value=.63
$face.Control('nosePronounced').Value=.59
$variant=[Forma.StudioLook]::Capture($face,'human','A')
$face.Control('bridge').Value=.39
$face.Control('tipLift').Value=.32
$face.Control('nosePronounced').Value=.42
$face.Control('eyeSize').Value=.48
$face.SetRgb('Hair',0x0311AA)
$face.SetRgb('RightEye',0x51AA21)
if (![Forma.Outfit]::Pick($face,'hairStyle',3)) {throw 'change hair'}
if (!$variant.Apply($face,'human',4) -or $face.Read('bridge') -ne [single]0.7 -or
    $face.Read('tipLift') -ne [single]0.63 -or $face.Read('nosePronounced') -ne [single]0.59) {throw 'restore all nose controls'}
function Test-UnaffectedDetails {
    if ($face.Read('eyeSize') -ne [single]0.48 -or $face.Rgb('Hair') -ne 0x0311AA -or
        $face.Rgb('RightEye') -ne 0x51AA21 -or [Forma.Outfit]::Index($face,'hairStyle') -ne 3) {throw 'zone leak'}
}
Test-UnaffectedDetails
if (!$face.Undo() -or $face.Read('bridge') -ne [single]0.39 -or $face.Read('tipLift') -ne [single]0.32 -or
    $face.Read('nosePronounced') -ne [single]0.42) {throw 'one undo for nose'}
Test-UnaffectedDetails
if (!$face.Undo() -or [Forma.Outfit]::Index($face,'hairStyle') -ne 0) {throw 'independent haircut undo'}
# Собственные данные прежних версий. Состав и границы не зависят от Capture или Attach.
$faceKeys = [ordered]@{
    '0.23'='headWidth jawsSize jawsPosition chinSize chinPosition chinPronounced cheekWidth eyeSpacing noseWidth nosePronounced mouthSize foreheadSize'
    '0.16'='mandibleSize eyeRotation noseInclination earsRotation earsPitch earsYaw'
    '0.17'='cheekPronounced eyeSize noseSize earsPosition'
    '0.14'='cheekSize lowCheekPosition EyePosition noseCurve'
    '0.50'='cheekHeight'
    '0.11'='lowCheekPronounced'
    '0.20'='BrowPosition lipsSize'
    '0.15'='nosePosition'
    '0.18'='foreheadPosition'
    '0.19'='earsSize'
}
$extraKeys = [ordered]@{
    '0.50'='bridge tipLift lipBow chinTaper outerLids highCheek leftBrow rightBrow leftCorner rightCorner leftCheek rightCheek warmth lightness matte freckles blemish lipColor lipPigment blush eyeShadow liner rightIris irisRing irisFibre catchLight roots tips hairShine browAngle lash scar spot decal decalX decalY decalSize posture idle walk expressive response pitch age'
    '0.16'='height legsSize lowerWeight armWidth'
    '0.12'='neckThickness legSeparation forearmLength'
    '0.13'='waist handsSize'
    '0.20'='upperMuscle'
    '0.18'='lowerMuscle'
    '0.17'='upperWeight'
    '0.14'='belly'
    '0.15'='armLength forearmWidth'
    '0.11'='feetSize'
}
$lengthKeys='hairLength','frontLength','sideLength','backLength'
$slotLimits=[ordered]@{hairStyle=8; top=3; bottom=3; shoes=2; wrist=2; beard=5}
$oldColors='skin','hair','eyes','rightEye','lips','shadow','blush','roots','tips','brows','top','bottom','shoes','accessory'
$neutral=[System.Collections.Generic.Dictionary[string,single]]::new()
foreach ($names in $faceKeys.Values) {
    foreach ($key in $names.Split(' ')) { $neutral[$key.Replace('cheekHeight','cheekPosition')]=.5 }
}

function New-PreviousLook([int]$version,[bool]$beard) {
    $look=[Forma.StudioLook]::new()
    $look.version=$version
    $look.title='Synthetic'
    $look.model='human'
    $channels=if($version -eq 1){3}else{14}
    for($i=0;$i -lt $channels;$i++) { $look.($oldColors[$i])='#'+(0x040810+$i).ToString('X6') }
    $values=[ordered]@{}
    foreach ($names in $faceKeys.Values) { foreach ($key in $names.Split(' ')) { $values[$key]=.5 } }
    $values['noseWidth']=.61
    if ($version -ge 2) {
        foreach ($names in $extraKeys.Values) { foreach ($key in $names.Split(' ')) { $values[$key]=.5 } }
        $values['freckles']=.66
        foreach ($key in $slotLimits.Keys) {
            if ($key -ne 'beard' -or $beard) { $values[$key]=.125 }
        }
    }
    if ($version -ge 3) { foreach ($key in $lengthKeys) { $values[$key]=.85 } }
    $look.shape=foreach ($pair in $values.GetEnumerator()) {
        [Forma.StudioLook+Field]@{ id=$pair.Key; value=$pair.Value }
    }
    return $look
}

foreach ($beard in $false,$true) {
    $target=[Forma.FaceProfile]::new($neutral)
    [Forma.StudioSettings]::Attach($target)
    [Forma.Outfit]::Attach($target,$beard)
    foreach ($set in $faceKeys,$extraKeys,@{'0.50'=($lengthKeys -join ' ')}) {
        foreach ($range in $set.GetEnumerator()) {
            foreach ($key in $range.Value.Split(' ')) {
                $d=$target.Control($key)
                if ([Math]::Abs($d.Min-(.5-[double]$range.Key)) -gt .000001 -or
                    [Math]::Abs($d.Max-(.5+[double]$range.Key)) -gt .000001 -or $d.Steps) {throw "limits $key"}
            }
        }
    }
    foreach ($key in $slotLimits.Keys) {
        if (!$beard -and $key -eq 'beard') { if ($target.Has($key)) {throw 'unexpected beard'}; continue }
        $d=$target.Control($key)
        if ($d.Min -ne 0 -or $d.Max -ne ($slotLimits[$key]/8) -or $d.Steps -ne 8) {throw "slot limits $key"}
    }
    foreach ($v in 3,2,1) {
        $old=New-PreviousLook $v $beard
        $target.Control('frontLength').Value=.21
        if ($target.Has('leftPupil')) { $target.Control('leftPupil').Value=.33 }
        if (!$old.Apply($target,'human') -or $target.Read('noseWidth') -ne [single]0.61) {throw "read v$v beard $beard"}
        foreach ($item in $old.shape) { if ($target.Read($item.id) -ne $item.value) {throw "v$v changed $($item.id)"} }
        if (($v -lt 3 -and $target.Read('frontLength') -ne .5) -or
            ($target.Has('leftPupil') -and $target.Read('leftPupil') -ne .5)) {throw "defaults v$v"}
        for($i=0;$i -lt 14;$i++) {
            $expected=if($v -eq 1 -and $i -ge 3){-1}else{0x040810+$i}
            if($target.Rgb([Forma.ToneChannel]$i) -ne $expected) {throw "v$v RGB $i"}
        }
        if (!$target.Undo() -or $target.CanUndo -or $target.Read('frontLength') -ne [single]0.21) {throw "one undo v$v"}
        foreach ($fault in 'duplicate','nan','version','short','replace') {
            $bad=New-PreviousLook $v $beard
            switch ($fault) {
                'duplicate' {$bad.shape[0].id=$bad.shape[1].id}
                'nan' {$bad.shape[1].value=[float]::NaN}
                'version' {$bad.version=1000}
                'short' {$bad.shape=$bad.shape[1..($bad.shape.Length-1)]}
                'replace' {$bad.shape[0].id=if ($v -eq 2) {'sideLength'} else {'leftPupil'}}
            }
            if ($bad.Apply($target,'human',4) -or $target.CanUndo -or !$target.CanRedo -or
                $target.Read('noseWidth') -ne .5 -or $target.Rgb('Skin') -ne -1) {throw "rollback v$v $fault"}
        }
        Write-Output "STUDIO_LEGACY_OK v$v beard=$beard keys=$($old.shape.Length) RGB=14"
    }
    $short=New-PreviousLook 3 $beard
    $short.shape=@($short.shape | Where-Object id -NotIn $lengthKeys)
    if ($short.Apply($target,'human')) {throw 'incomplete v3'}
    if (!(New-PreviousLook 3 $beard).Apply($target,'human') -or !(New-PreviousLook 2 $beard).Apply($target,'human') -or
        $target.Read('hairLength') -ne .5 -or $target.Read('freckles') -ne [single]0.66 -or
        !$target.Undo() -or $target.Read('backLength') -ne [single]0.85) {throw 'v2 migration undo'}
    if ((New-PreviousLook 3 (!$beard)).Apply($target,'human')) {throw 'wrong beard schema'}
}
# v4 сохраняет набор v3 и добавляет только целые группы, привязанные к модели.
$target.Cancel()
$early=New-PreviousLook 3 $true
$early.version=4
if (!$early.Apply($target,'human') -or !$target.Undo()) {throw 'v4 without optional sections'}
if (!$target.Has('leftPupil')) { throw 'missing eye extension' }
$target.Control('leftPupil').Value=.76
$target.Control('rightLash').Value=.25
$target.Commit()
$eyeDoc=[Forma.StudioLook]::Capture($target,'human','Separate eyes')
$eyes=@($eyeDoc.extensions | Where-Object id -CEQ 'eyes')
if ($eyeDoc.version -ne 4 -or $eyes.Count -ne 1 -or $eyes[0].version -ne 1 -or $eyes[0].fields.Length -ne 8 -or
    $eyeDoc.shape.Length -ne 103 -or $eyeDoc.shape.id -contains 'leftPupil') {throw 'bad v4 layout'}
if (!$early.Apply($target,'human',3) -or $target.Read('leftPupil') -ne .5 -or $target.Read('rightLash') -ne .5 -or
    !$target.Undo() -or $target.Read('leftPupil') -ne [single]0.76 -or $target.Read('rightLash') -ne .25) {throw 'neutral missing v4 group'}
$partial=[Forma.StudioLook]::Capture($target,'human','Missing value')
$eyeFields=($partial.extensions | Where-Object id -CEQ 'eyes').fields
$at=[Array]::IndexOf($eyeFields.id,'leftPupil')
$eyeFields[$at]=[Forma.StudioLook+Field]::new()
$eyeFields[$at].id='leftPupil'
if ($partial.Apply($target,'human') -or !$target.CanRedo -or $target.CanUndo -or
    $target.Read('leftPupil') -ne [single]0.76) {throw 'absent value became zero'}
foreach ($fault in 'unknown','version','duplicate','null','empty','missing','repeated','base','range','nan','v3') {
    $bad=[Forma.StudioLook]::Capture($target,'human','Broken')
    $bad.shape[0].value=.52
    $block=$bad.extensions[0]
    switch ($fault) {
        'unknown' { $block.id='other' }
        'version' { $block.version=2 }
        'duplicate' { $bad.extensions=@($block,$block) }
        'null' { $bad.extensions[0]=$null }
        'empty' { $block.fields=@() }
        'missing' { $block.fields=$block.fields[0..6] }
        'repeated' { $block.fields[0].id=$block.fields[1].id }
        'base' { $block.fields[0].id='headWidth' }
        'range' { $block.fields[0].value=1.5 }
        'nan' { $block.fields[0].value=[float]::NaN }
        'v3' { $bad.version=3 }
    }
    if ($bad.Apply($target,'human',4) -or $target.CanUndo -or !$target.CanRedo -or
        $target.Read('leftPupil') -ne [single]0.76 -or $target.Rgb('Skin') -ne -1) {throw "accepted bad group $fault"}
}
if (!$target.Redo() -or !$eyeDoc.Apply($target,'human') -or $target.Read('rightLash') -ne .25 -or
    $target.Read('leftPupil') -ne [single]0.76) {throw 'v4 roundtrip'}
'STUDIO_LOOK_V4_OK legacy 6 optional eyes rollback'
if (!$target.Has('restCorners')) {throw 'missing rest block'}
$target.Commit()
[Forma.StudioSettings]::SetRest($target,.31,.62,.74)
if (!$target.Undo() -or $target.CanUndo -or !$target.Redo()) {throw 'one rest preset'}
$current=[Forma.StudioLook]::Capture($target,'human','Rest')
$rest=@($current.extensions | Where-Object id -CEQ 'rest')
if ($rest.Count -ne 1 -or $rest[0].fields.Length -ne 3 -or $rest[0].version -ne 1 -or
    ($rest[0].fields.id -join ' ') -cne 'restBrow restCorners restEyes') {throw 'rest fields'}
$eyeDoc.extensions=@($eyes[0])
if (!$eyeDoc.Apply($target,'human') -or $target.Read('restCorners') -ne .5 -or
    $target.Read('leftPupil') -ne [single]0.76) {throw 'previous v4 eye document'}
if (!$current.Apply($target,'human',[Forma.StudioSettings]::Rest) -or
    $target.Read('restBrow') -ne [single]0.31 -or $target.Read('restEyes') -ne [single]0.62 -or
    $target.Read('restCorners') -ne [single]0.74 -or !$target.Undo()) {throw 'rest partial restore'}
$rest[0].fields=$rest[0].fields[0..1]
if ($current.Apply($target,'human') -or !$target.CanRedo -or $target.Read('restCorners') -ne .5) {throw 'partial rest data'}
'STUDIO_LOOK_REST_OK prior v4 partial restore undo'

$target.Cancel()
if (!$target.Has('curlStrength') -or !$target.Has('curlCycles') -or $target.Read('curlStrength') -ne 0) {throw 'neutral curl'}
[Forma.StudioSettings]::SetCurl($target, .72, .89)
$waves=[Forma.StudioLook]::Capture($target,'human','Waves')
if (!$target.Undo() -or $target.CanUndo -or $target.Read('curlStrength') -ne 0 -or !$target.Redo()) {throw 'one curl'}
if (!$eyeDoc.Apply($target,'human') -or $target.Read('curlStrength') -ne 0) {throw 'old curl default'}
if (!$waves.Apply($target,'human')) {throw 'restore waves'}
if ($target.Read('curlCycles') -ne [single]0.89 -or $target.Read('curlStrength') -ne [single]0.72) {throw "curl migration $($target.Read('curlCycles')) $($target.Read('curlStrength'))"}
'STUDIO_LOOK_CURL_OK legacy and undo'

$target.Cancel()
if (!$target.Has('rootEnd') -or !$target.Has('tipStart') -or !$target.Has('linkBeard') -or !$target.Has('linkBrows')) {throw 'missing hair dye'}
if ($target.Read('linkBeard') -ne 0 -or $target.Read('linkBrows') -ne 0) {throw 'unexpected initial link'}
$target.SetRgb('Hair',0x0311AA)
$target.SetRgb('Roots',0)
$target.SetRgb('Tips',0xFFFFFF)
$target.Control('rootEnd').Value=.21
$target.Control('tipStart').Value=.93
$target.Control('hairShine').Value=.91
$target.Control('linkBeard').Value=1
$target.Control('hairStyle').Value=.25
$doc=[Forma.StudioLook]::Capture($target,'human','Dye')
if ($doc.roots -cne '#000000' -or $doc.hair -cne '#0311AA' -or $doc.tips -cne '#FFFFFF') {throw 'changed RGB'}
$target.Cancel()
$receiver=[Forma.FaceProfile]::new($dna)
[Forma.StudioSettings]::Attach($receiver)
[Forma.Outfit]::Attach($receiver,$false)
$receiver.Control('hairStyle').Value=.875
$receiver.Control('curlStrength').Value=.6
$receiver.Control('hairShine').Value=.15
$receiver.SetRgb('Brows',0x351514)
$receiver.Commit()
if (!$doc.Apply($target,'human')) {throw 'read saved dye'}
if (![Forma.StudioSettings]::CopyHairDye($target,$receiver) -or
    $receiver.Rgb('Hair') -ne 0x0311AA -or $receiver.Rgb('Roots') -ne 0 -or $receiver.Rgb('Tips') -ne 0xFFFFFF -or
    $receiver.Read('rootEnd') -ne [single]0.21 -or $receiver.Read('tipStart') -ne [single]0.93 -or
    $receiver.Read('hairStyle') -ne .875 -or $receiver.Read('curlStrength') -ne [single]0.6 -or
    $receiver.Read('hairShine') -ne [single]0.15 -or
    $receiver.Read('linkBeard') -ne 0 -or $receiver.Rgb('Brows') -ne 0x351514) {throw 'selective hair dye'}
if (!$receiver.Undo() -or $receiver.CanUndo -or $receiver.Rgb('Hair') -eq 0x0311AA) {throw 'one dye action'}
if (!$doc.Apply($target,'human') -or $target.Read('linkBeard') -ne 1 -or $target.Read('hairStyle') -ne .25) {throw 'full hair load'}
if (!$eyeDoc.Apply($target,'human') -or $target.Read('rootEnd') -ne .5 -or $target.Read('tipStart') -ne .5) {throw 'neutral transitions'}
$receiver.Control('linkBrows').Value=1
$receiver.Commit()
$receiver.SetRgb('Brows',0xCEBA9E)
if ($receiver.Read('linkBrows') -ne 0 -or !$receiver.Undo() -or $receiver.Read('linkBrows') -ne 1 -or
    $receiver.Rgb('Brows') -ne 0x351514) {throw 'manual brow unlinks in one action'}
'STUDIO_DYE_OK transitions links RGB lossless partial undo'
'STUDIO_LOOK_OK fields ids partial invalid rollback local nose'

# Независимый пример v4 со скрытой поддёвкой и несвязанными RGB.
$target.Cancel()
[void][Forma.OutfitSet]::Select($target,3)
[Forma.Outfit]::Set($target,2)
if (![Forma.Outfit]::Pick($target,'inner',1)) {throw 'fixture inner'}
[void][Forma.OutfitSet]::Select($target,0)
$target.SetRgb('Hair',0x0311AA)
$target.SetRgb('Roots',0)
$target.SetRgb('Tips',0xFFFFFF)
[Forma.StudioSettings]::SetRest($target,.31,.62,.74)
$hidden=[Forma.StudioLook]::Capture($target,'human','Hidden')
$target.Cancel()
if (!$hidden.Apply($target,'human') -or [Forma.OutfitSet]::Active($target) -ne 0 -or
    [Forma.OutfitSet]::Item($target,3,'inner') -ne 1 -or $target.Read('restEyes') -ne [single]0.62 -or
    $target.Rgb('Roots') -ne 0 -or $target.Rgb('Tips') -ne 0xFFFFFF -or !$target.Undo()) {throw 'hidden v4 roundtrip'}
foreach ($fault in 'unknown','duplicate','version','model','conflict') {
    if (!$target.Redo()) {throw 'missing redo'}
    $bad=[Forma.StudioLook]::Capture($target,'human','Hidden')
    if (!$target.Undo()) {throw 'missing undo'}
    $part=($bad.extensions | Where-Object id -ceq 'outfits').fields
    $inner=$part | Where-Object id -ceq 'outfit3_inner'
    switch ($fault) {
        'unknown' { $inner.id='missing' }
        'duplicate' { $inner.id='outfit3_top' }
        'version' { $bad.version=5 }
        'model' { $bad.model='absent' }
        'conflict' { ($part | Where-Object id -ceq 'outfit3_top').value=.125 }
    }
    if ($bad.Apply($target,'human',4) -or $target.CanUndo -or !$target.CanRedo -or
        $target.Rgb('Hair') -ne -1) {throw "partial load mutated draft $fault"}
}
if (!$target.Redo() -or $target.Rgb('Hair') -ne 0x0311AA) {throw 'rollback lost redo'}
'M02_LOOK_OK v1-v4 hidden unknown duplicate version model conflict redo'

$palette=[Forma.HairDyeRecipe]::Capture($target)
$target.Cancel()
$receiver.Commit()
if ($palette.hair -cne '#0311AA' -or $palette.roots -cne '#000000' -or $palette.tips -cne '#FFFFFF' -or
    !$palette.Apply($receiver) -or $receiver.Rgb('Hair') -ne 0x0311AA -or $receiver.Read('hairStyle') -ne .875 -or
    $receiver.Read('hairShine') -ne [single]0.15 -or !$receiver.Undo() -or $receiver.CanUndo) {throw 'independent recipe'}
foreach ($fault in 'version','rootEnd','tipStart','tipLight','rootShade','color','badRoot','empty') {
    $bad=[Forma.HairDyeRecipe]@{version=1; hair='#0311AA'; roots='base'; tips='#FFFFFF'
        rootShade=.5; tipLight=.5; rootEnd=.21; tipStart=.93}
    switch ($fault) {
        'version' {$bad.version=0}
        'rootEnd' {$bad.rootEnd=[float]::NaN}
        'tipStart' {$bad.tipStart=1.1}
        'tipLight' {$bad.tipLight=-1}
        'rootShade' {$bad.rootShade=[float]::PositiveInfinity}
        'color' {$bad.hair='not-a-color'}
        'badRoot' {$bad.roots='copper'}
        'empty' {$bad.tips=$null}
    }
    if ($bad.Apply($receiver) -or $receiver.CanUndo -or !$receiver.CanRedo) {throw "bad palette $fault"}
}
if (!$receiver.Redo() -or $receiver.Rgb('Hair') -ne 0x0311AA) {throw 'corruption broke palette redo'}
$target.SetTone('Hair',3)
if (![Forma.HairDyeRecipe]::Capture($target).Apply($receiver) -or $receiver.Tone('Hair') -ne 3 -or
    $receiver.Rgb('Roots') -ne -1) {throw 'named hair or base'}
'M02_PALETTE_OK standalone RGB named base selective rollback redo'
