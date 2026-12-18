param([string]$Dir, [switch]$Check)

$voiceArgs = @('-P', (Join-Path $PSScriptRoot 'make_voice.py'))
if ($Dir) { $voiceArgs += @('--cache', $Dir) }
if ($Check) { $voiceArgs += '--check' }
& python @voiceArgs
exit $LASTEXITCODE
