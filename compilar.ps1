# Recompila o PrintClaude.exe (feche o programa antes)
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /codepage:65001 /target:winexe /optimize+ "/out:$PSScriptRoot\PrintClaude.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "$PSScriptRoot\PrintClaude.cs"
exit $LASTEXITCODE
