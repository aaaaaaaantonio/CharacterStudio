$ErrorActionPreference='Stop'
$r="$PSScriptRoot/../Runtime"
Add-Type -Path "$r/FaceDraft.cs","$r/OutfitSet.cs","$r/Outfit.cs","$r/StudioSettings.cs","$r/SkinLayers.cs","$r/StudioLook.cs","$r/ProfileSchema.cs"

# Прототип ADR M02. Единственный вход — синтетический профиль. Записи в каталог игрока нет.
function New-MigrationProfile {
    $dna=[System.Collections.Generic.Dictionary[string,single]]::new()
    $dna['noseWidth']=.5
    $face=[Forma.FaceProfile]::new($dna)
    [Forma.StudioSettings]::Attach($face)
    [Forma.Outfit]::Attach($face,$true)
    return $face
}
function ConvertTo-ProbeV5([Forma.StudioLook]$Source) {
    $target=New-MigrationProfile
    if (!$Source.Apply($target,'one')) {throw 'Invalid input'}
    $schema=[Forma.ProfileSchema]::Describe($target,'one')
    $copy=[Forma.StudioLook]::Capture($target,'one',$Source.title)
    $copy.thumbnail=$Source.thumbnail
    $doc=$copy | ConvertTo-Json -Depth 10 -Compress | ConvertFrom-Json -AsHashtable
    $doc.Remove('ValidHeader')
    $doc.version=5
    $doc['meshId']=$schema.MeshId
    $items=[Collections.Generic.List[object]]::new()
    function Select-ScalarFields($fields) {
        foreach ($field in $fields) {
            $rule=$schema.Fields[$field.id]
            if ($rule.Unit -ne 'item') { $field; continue }
            $slot=$field.id -creplace '^outfit[1-3]_',''
            $key=[Forma.ProfileSchema]::ItemId($slot,[int]($field.value*$rule.Steps))
            if (!$key) {throw 'Missing item'}
            $items.Add([ordered]@{fieldId=$field.id;itemId=$key})
        }
    }
    $doc.shape=@(Select-ScalarFields $doc.shape)
    foreach ($section in $doc.extensions) { $section.fields=@(Select-ScalarFields $section.fields) }
    $doc['items']=$items.ToArray()
    return $doc
}
function ConvertFrom-ProbeV5($Source) {
    $profile=New-MigrationProfile
    $schema=[Forma.ProfileSchema]::Describe($profile,'one')
    $json=$Source | ConvertTo-Json -Depth 10 -Compress
    if ($Source.version -ne 5 -or $Source.model -cne 'one' -or $Source.meshId -cne $schema.MeshId -or
        [Text.Encoding]::UTF8.GetByteCount($json) -gt [Forma.StudioLook]::MaxBytes) {return $null}
    $copy=$json | ConvertFrom-Json -AsHashtable
    $seen=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $expected=@($schema.Fields.Values | Where-Object Unit -eq 'item')
    if ($copy.items.Count -ne $expected.Count) {return $null}
    foreach($row in $copy.items) {
        $key=$row.fieldId
        $rule=$schema.Fields[$key]
        if ($null -eq $rule -or $rule.Unit -cne 'item' -or !$seen.Add($key)) {return $null}
        $slot=$key -creplace '^outfit[1-3]_',''
        $codes=@(0..([int]($rule.Max*$rule.Steps)) | Where-Object {
            [Forma.ProfileSchema]::ItemId($slot,$_) -ceq $row.itemId
        })
        if ($codes.Count -ne 1) {return $null}
        $value=[ordered]@{id=$key;value=$codes[0]/$rule.Steps}
        if ($rule.Section.Length -eq 0) { $copy.shape+=@($value) }
        else {
            $groups=@($copy.extensions | Where-Object id -ceq $rule.Section)
            if ($groups.Count -ne 1) {return $null}
            $groups[0].fields+=@($value)
        }
    }
    $copy.Remove('items')
    $copy.Remove('meshId')
    $copy.version=4
    $old=[Forma.StudioLook]$copy
    if (!$old.Apply($profile,'one')) {return $null}
    $result=[Forma.StudioLook]::Capture($profile,'one',$old.title)
    $result.thumbnail=$old.thumbnail
    return $result
}

$face=New-MigrationProfile
$face.Control('leftNoseWing').Value=.78
[void][Forma.Outfit]::Pick($face,'hairStyle',5)
foreach ($set in 0..3) {
    [void][Forma.OutfitSet]::Select($face,$set)
    [Forma.Outfit]::Set($face,2)
    $face.SetRgb('Top',0x031100+$set)
}
$doc=[Forma.StudioLook]::Capture($face,'one','Migration')
$doc.thumbnail=[Convert]::ToBase64String([byte[]]::new(27648))
$before=ConvertTo-Json $doc -Depth 10 -Compress
$next=ConvertTo-ProbeV5 $doc
if ($next.version -ne 5 -or $next.items.Count -ne 22 -or $next.shape.id -contains 'hairStyle' -or
    ($next.items|Where-Object fieldId -ceq hairStyle).itemId -cne 'hair.curve-under' -or
    ($next.items|Where-Object fieldId -ceq outfit2_top).itemId -cne 'top.hoodie') {throw 'identity conversion'}
[array]::Reverse($next.items)
$again=ConvertFrom-ProbeV5 $next
if ((ConvertTo-Json $again -Depth 10 -Compress) -cne $before) {throw 'v4-v5-v4 data loss'}
foreach ($fault in 'duplicate','newItem','mesh','missing') {
    $broken=$next | ConvertTo-Json -Depth 10 -Compress | ConvertFrom-Json -AsHashtable
    switch ($fault) {
        'duplicate' {$broken.items[0].fieldId=$broken.items[1].fieldId}
        'newItem' {($broken.items|Where-Object fieldId -ceq hairStyle).itemId='hair.synthetic-ninth'}
        'mesh' {$broken.meshId='new-mesh'}
        'missing' {$broken.items=$broken.items[1..21]}
    }
    if ($null -ne (ConvertFrom-ProbeV5 $broken)) {throw "Lossy downgrade $fault"}
}
if ((ConvertTo-Json $doc -Depth 10 -Compress) -cne $before) {throw 'original changed'}
$doc.version=5
if ($doc.Apply($face,'one')) {throw 'prototype activated in runtime'}
'M02_MIGRATION_OK v4-v5-v4 items=22 hidden colors thumbnail unchanged newItem rejected'
