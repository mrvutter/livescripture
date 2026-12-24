New-Item -ItemType Directory -Force "$PSScriptRoot\src" | Out-Null; Add-Type -A System.Speech
$f=New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(16000,[System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen,[System.Speech.AudioFormat.AudioChannel]::Mono)
$i=0; foreach($l in Get-Content "$PSScriptRoot\lines.txt"){ foreach($v in 'David','Zira'){ $s=New-Object System.Speech.Synthesis.SpeechSynthesizer; $s.SelectVoice("Microsoft $v Desktop"); $s.Rate=-1; $s.SetOutputToWaveFile(("$PSScriptRoot\src\{0:00}-$v.wav" -f $i),$f); $s.Speak($l); $s.Dispose() }; $i++ }
