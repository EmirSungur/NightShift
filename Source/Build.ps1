# Compiles the C# sources into a single NightShift.exe and points the desktop shortcut at it.
# -Out and -Extra are for test builds: they write elsewhere and skip the shortcut.
param([string]$Out, [string[]]$Extra = @())

$exe = if ($Out) { $Out } else { Join-Path (Split-Path $PSScriptRoot) 'NightShift.exe' }
$net = "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"

$options = @(
    '/nologo', '/target:winexe', '/optimize+', "/out:$exe", "/win32icon:$PSScriptRoot\NightShift.ico",
    "/resource:$PSScriptRoot\NightShift.ico,NightShift.ico",
    "/resource:$PSScriptRoot\Main.xaml,Main.xaml",
    "/resource:$PSScriptRoot\Warn.xaml,Warn.xaml",
    "/reference:$net\WPF\PresentationFramework.dll", "/reference:$net\WPF\PresentationCore.dll",
    "/reference:$net\WPF\WindowsBase.dll", "/reference:$net\System.Xaml.dll",
    "/reference:$net\System.Windows.Forms.dll"
)
& "$net\csc.exe" @options @Extra "$PSScriptRoot\NightShift.cs" "$PSScriptRoot\Steam.cs" "$PSScriptRoot\Epic.cs" "$PSScriptRoot\Strings.cs" "$PSScriptRoot\AssemblyInfo.cs"
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }

if (-not $Out) {
    $link = Join-Path ([Environment]::GetFolderPath('Desktop')) 'NightShift.lnk'
    $s = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
    $s.TargetPath = $exe
    $s.Arguments = ''
    $s.WorkingDirectory = Split-Path $exe
    $s.IconLocation = "$exe,0"
    $s.WindowStyle = 1
    $s.Save()
}
"Done: $exe"
