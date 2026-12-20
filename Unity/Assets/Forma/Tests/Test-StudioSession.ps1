$ErrorActionPreference='Stop'
$r="$PSScriptRoot/../Runtime"
if(!(Test-Path -LiteralPath "$r/StudioSession.cs")){ throw 'No portable studio session' }
Add-Type -Path "$r/StudioSession.cs","$r/FaceDraft.cs","$r/StudioSettings.cs","$r/StudioLook.cs","$r/OutfitSet.cs","$r/Outfit.cs","$r/SkinLayers.cs"

$genes=[System.Collections.Generic.Dictionary[string,single]]::new()
$genes.Add('noseWidth',0.5)
$profile=[Forma.FaceProfile]::new($genes)
[Forma.StudioSettings]::Attach($profile)
[Forma.Outfit]::Attach($profile,$false)
$profile.SetRgb('Hair',0x0311AA)
$look=[Forma.StudioLook]::Capture($profile,'one','Original')
$events=[System.Collections.Generic.List[Forma.StudioResult]]::new()
$handler=[Action[Forma.StudioResult]]{
    param($eventResult)
    $events.Add($eventResult)
    if (!$session.IsFinished -or $session.TryFinish('Cancelled')) { throw 'callback re-entered active session' }
}
$session=[Forma.StudioSession]::new($null,$handler)
if ($null -ne $session.Initial -or $session.TryFinish('Applied') -or
    $session.TryFinish([Enum]::ToObject([Forma.StudioOutcome],99)) -or
    $session.TryFinish('Cancelled',$look) -or $session.IsFinished -or $events.Count) {throw 'invalid result consumed callback'}
if (!$session.TryFinish('Applied',$look) -or $session.TryFinish('Interrupted') -or
    $events.Count -ne 1 -or $events[0].Outcome.ToString() -ne 'Applied') {throw 'new appearance'}
$session=[Forma.StudioSession]::new($look,$handler)
$before=ConvertTo-Json $look -Depth 9 -Compress
$look.title='Modified by caller'
$look.shape[0].value=0
$look.extensions[0].fields[0].value=0.232
$look.extensions[0].id='other'
$look.extensions[1]=$null
if ((ConvertTo-Json $session.Initial -Depth 9 -Compress) -cne $before -or
    (ConvertTo-Json $events[0].Look -Depth 9 -Compress) -cne $before) {throw 'shared fields'}
$session.Initial.title='Modified by adapter'
if ($events[0].Look.title -cne 'Original' -or !$session.TryFinish('Cancelled')){throw 'shared output'}
foreach($reason in 'Interrupted','InvalidLook','LoadFailed'){
    $session=[Forma.StudioSession]::new($null,$handler)
    if (!$session.TryFinish($reason) -or $events[-1].Outcome.ToString() -cne $reason -or $session.TryFinish('Applied',$events[0].Look)) {throw $reason}
}
if($events.Count -ne 5 -or @($events | Where-Object { $null -ne $_.Look }).Count -ne 1) {throw 'cancel leaked data'}
foreach($fault in 'extension','field','value','shape','count') {
    $bad=[Forma.StudioLook]::Capture($profile,'one','Invalid')
    switch($fault) {
        'extension' {$bad.extensions[0]=$null}
        'field' {$bad.extensions[0].fields[0]=$null}
        'value' {$bad.extensions[0].fields[0].value=[float]::NaN}
        'shape' {$bad.shape=$null}
        'count' {$bad.extensions[0].fields=@($bad.shape[0])*4096}
    }
    $failed=$false
    try { [void][Forma.StudioSession]::new($bad,$handler) } catch [ArgumentException] {$failed=$true}
    if (!$failed) {throw "accepted bad request $fault"}
    $session=[Forma.StudioSession]::new($null,$handler)
    if ($session.TryFinish('Applied',$bad) -or !$session.TryFinish('InvalidLook')) {throw "published bad data $fault"}
}
$session=[Forma.StudioSession]::new($null,[Action[Forma.StudioResult]]{throw 'client exception'})
$threw=$false
try {[void]$session.TryFinish('Cancelled')} catch {$threw=$true}
if (!$threw -or !$session.IsFinished -or $session.TryFinish('Cancelled')) {throw 'host retried a throwing callback'}
'CS20_SESSION_OK create edit snapshots callbacks invalid repeated throw'

$profile.Commit()
$profile.SetRgb('Hair',0xFFFFFF)
if (!$profile.Undo()) {throw 'fixture undo'}
$original=[Forma.StudioLook]::Capture($profile,'one','Unchanged')
$before=ConvertTo-Json $original -Depth 9 -Compress
$session=[Forma.StudioSession]::new($original,$handler)
$count=$events.Count
if ($session.Initial.Apply($profile,'incompatible') -or $profile.CanUndo -or !$profile.CanRedo -or
    !$session.TryFinish('Cancelled') -or $events.Count -ne $count+1 -or $events[-1].Look -ne $null -or
    $events[-1].Outcome.ToString() -cne 'Cancelled' -or $session.TryFinish('Applied',$original) -or
    (ConvertTo-Json $original -Depth 9 -Compress) -cne $before -or !$profile.Redo() -or
    $profile.Rgb('Hair') -ne 0xFFFFFF) {throw 'incompatible model changed user data'}
'M02_SESSION_OK incompatible cancel once redo'
foreach ($fault in 'duplicateField','duplicateGroup','badGroupVersion','oversize','tooMany','tooManyFields') {
    $bad=[Forma.StudioLook]::Capture($profile,'one','Invalid')
    switch ($fault) {
        'duplicateField' {$bad.extensions[0].fields[0].id=$bad.shape[0].id}
        'duplicateGroup' {$bad.extensions+=@($bad.extensions[0])}
        'badGroupVersion' {$bad.extensions[0].version=2}
        'oversize' {$bad.shape=@($bad.shape[0])*257}
        'tooMany' {$bad.extensions=@($bad.extensions[0])*33}
        'tooManyFields' {$bad.extensions[0].fields=@($bad.shape[0])*257}
    }
    $session=[Forma.StudioSession]::new($null,$handler)
    if ($session.TryFinish('Applied',$bad) -or !$session.TryFinish('InvalidLook')) {throw "malformed snapshot $fault"}
}
'M02_LIMITS_OK headers arrays unique field IDs version'
$profile.Control('rightNoseWing').Value=.78
foreach ($fault in 'single','range','swappedId','misplaced') {
    $bad=[Forma.StudioLook]::Capture($profile,'one','Invalid')
    $pair=$bad.extensions | Where-Object id -ceq 'noseWings'
    switch ($fault) {
        'single' {$pair.fields=@($pair.fields[0])}
        'range' {$pair.fields[0].value=-.1}
        'swappedId' {$pair.fields[0].id='otherWing'}
        'misplaced' {$pair.id='wrongSection'}
    }
    $session=[Forma.StudioSession]::new($null,$handler)
    if ($session.TryFinish('Applied',$bad) -or !$session.TryFinish('InvalidLook')) {throw "accepted invalid wing $fault"}
}
'M02_PAIR_OK snapshot refuses malformed wings'
