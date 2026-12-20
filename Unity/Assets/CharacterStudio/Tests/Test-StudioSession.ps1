$ErrorActionPreference='Stop'
$r="$PSScriptRoot/../Runtime"
if(!(Test-Path -LiteralPath "$r/StudioSession.cs")){ throw 'No portable studio session' }
Add-Type -Path "$r/StudioSession.cs","$r/FaceDraft.cs","$r/StudioSettings.cs","$r/StudioLook.cs","$r/OutfitSet.cs","$r/Outfit.cs","$r/SkinLayers.cs"

$genes=[System.Collections.Generic.Dictionary[string,single]]::new()
$genes.Add('noseWidth',0.5)
$profile=[CharacterStudio.FaceProfile]::new($genes)
[CharacterStudio.StudioSettings]::Attach($profile)
[CharacterStudio.Outfit]::Attach($profile,$false)
$profile.SetRgb('Hair',0x0311AA)
$look=[CharacterStudio.StudioLook]::Capture($profile,'one','Original')
$events=[System.Collections.Generic.List[CharacterStudio.StudioResult]]::new()
$handler=[Action[CharacterStudio.StudioResult]]{
    param($eventResult)
    $events.Add($eventResult)
    if (!$session.IsFinished -or $session.TryFinish('Cancelled')) { throw 'callback re-entered active session' }
}
$session=[CharacterStudio.StudioSession]::new($null,$handler)
if ($null -ne $session.Initial -or $session.TryFinish('Applied') -or
    $session.TryFinish([Enum]::ToObject([CharacterStudio.StudioOutcome],99)) -or
    $session.TryFinish('Cancelled',$look) -or $session.IsFinished -or $events.Count) {throw 'invalid result consumed callback'}
if (!$session.TryFinish('Applied',$look) -or $session.TryFinish('Interrupted') -or
    $events.Count -ne 1 -or $events[0].Outcome.ToString() -ne 'Applied') {throw 'new appearance'}
$session=[CharacterStudio.StudioSession]::new($look,$handler)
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
    $session=[CharacterStudio.StudioSession]::new($null,$handler)
    if (!$session.TryFinish($reason) -or $events[-1].Outcome.ToString() -cne $reason -or $session.TryFinish('Applied',$events[0].Look)) {throw $reason}
}
if($events.Count -ne 5 -or @($events | Where-Object { $null -ne $_.Look }).Count -ne 1) {throw 'cancel leaked data'}
foreach($fault in 'extension','field','value','shape','count') {
    $bad=[CharacterStudio.StudioLook]::Capture($profile,'one','Invalid')
    switch($fault) {
        'extension' {$bad.extensions[0]=$null}
        'field' {$bad.extensions[0].fields[0]=$null}
        'value' {$bad.extensions[0].fields[0].value=[float]::NaN}
        'shape' {$bad.shape=$null}
        'count' {$bad.extensions[0].fields=@($bad.shape[0])*4096}
    }
    $failed=$false
    try { [void][CharacterStudio.StudioSession]::new($bad,$handler) } catch [ArgumentException] {$failed=$true}
    if (!$failed) {throw "accepted bad request $fault"}
    $session=[CharacterStudio.StudioSession]::new($null,$handler)
    if ($session.TryFinish('Applied',$bad) -or !$session.TryFinish('InvalidLook')) {throw "published bad data $fault"}
}
$session=[CharacterStudio.StudioSession]::new($null,[Action[CharacterStudio.StudioResult]]{throw 'client exception'})
$threw=$false
try {[void]$session.TryFinish('Cancelled')} catch {$threw=$true}
if (!$threw -or !$session.IsFinished -or $session.TryFinish('Cancelled')) {throw 'host retried a throwing callback'}
'CS20_SESSION_OK create edit snapshots callbacks invalid repeated throw'
