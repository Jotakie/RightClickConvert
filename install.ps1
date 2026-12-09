# Installs RightClickConvert for the current user (no admin needed).
# Builds RightClickConvert.exe with the C# compiler that ships with Windows, then adds a
# "Convert to" submenu to the right-click menu of supported files.
$ErrorActionPreference = 'Stop'

$installDir = Join-Path $env:LOCALAPPDATA 'RightClickConvert'
$exe        = Join-Path $installDir 'RightClickConvert.exe'
$fw         = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
if (-not (Test-Path "$fw\csc.exe")) { $fw = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319" }
if (-not (Test-Path "$fw\csc.exe")) { throw ".NET Framework 4 compiler not found (csc.exe)." }
$winmd      = "$env:WINDIR\System32\WinMetadata"

New-Item -ItemType Directory -Force -Path $installDir | Out-Null

Write-Host 'Building RightClickConvert.exe...'
$refs = @(
    "$fw\WPF\PresentationCore.dll", "$fw\WPF\WindowsBase.dll", "$fw\System.Xaml.dll",
    "$fw\System.Windows.Forms.dll", "$fw\System.Drawing.dll",
    "$fw\System.Runtime.dll",
    "$winmd\Windows.Foundation.winmd", "$winmd\Windows.Media.winmd", "$winmd\Windows.Storage.winmd"
) | ForEach-Object { "/r:$_" }
& "$fw\csc.exe" /nologo /optimize /target:winexe /out:"$exe" @refs "$PSScriptRoot\src\RightClickConvert.cs"
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

# Icons from Windows' own imageres.dll
$ico = @{ menu = 'imageres.dll,67'; image = 'imageres.dll,126'; icon = 'imageres.dll,186'
          pdf = 'imageres.dll,97'; audio = 'imageres.dll,125'; video = 'imageres.dll,127' }

# Menu entries: format = (label, icon)
$imageTargets = [ordered]@{ png='PNG','image'; jpg='JPG','image'; bmp='BMP','image'; gif='GIF','image'
                            tiff='TIFF','image'; ico='ICO (icon)','icon'; pdf='PDF','pdf' }
$audioTargets = [ordered]@{ mp3='MP3','audio'; m4a='M4A (AAC)','audio'; wav='WAV','audio'
                            flac='FLAC','audio'; wma='WMA','audio' }
$videoTargets = [ordered]@{ mp4='MP4 (H.264)','video'; wmv='WMV','video'
                            mp3='MP3 (audio only)','audio'; m4a='M4A (audio only)','audio'; wav='WAV (audio only)','audio' }

# Input extensions per group. WebP/HEIC/etc. work when their Windows codecs are installed.
$groups = @(
    @{ exts = '.png','.jpg','.jpeg','.jfif','.bmp','.gif','.tif','.tiff','.ico','.webp','.heic'; targets = $imageTargets },
    @{ exts = '.mp3','.wav','.m4a','.aac','.wma','.flac';                                         targets = $audioTargets },
    @{ exts = '.mp4','.m4v','.mov','.wmv','.avi','.mkv','.3gp';                                   targets = $videoTargets }
)
$family = @{ '.jpeg' = 'jpg'; '.jfif' = 'jpg'; '.tif' = 'tiff' }

foreach ($g in $groups) {
    foreach ($ext in $g.exts) {
        $srcFmt = if ($family[$ext]) { $family[$ext] } else { $ext.TrimStart('.') }
        $root   = "HKCU:\Software\Classes\SystemFileAssociations\$ext\shell\RightClickConvert"
        if (Test-Path $root) { Remove-Item $root -Recurse -Force }   # clean re-install
        New-Item -Path $root -Force | Out-Null
        Set-ItemProperty -Path $root -Name 'MUIVerb'     -Value 'Convert to'
        Set-ItemProperty -Path $root -Name 'Icon'        -Value $ico.menu
        Set-ItemProperty -Path $root -Name 'SubCommands' -Value ''

        $i = 0
        foreach ($fmt in $g.targets.Keys) {
            if ($fmt -eq $srcFmt) { continue }
            $i++
            $label, $icon = $g.targets[$fmt]
            $key = "$root\shell\{0:D2}-$fmt" -f $i
            New-Item -Path "$key\command" -Force | Out-Null
            Set-ItemProperty -Path $key -Name 'MUIVerb' -Value $label
            Set-ItemProperty -Path $key -Name 'Icon'    -Value $ico[$icon]
            Set-Item -Path "$key\command" -Value "`"$exe`" $fmt `"%1`""
        }
    }
}

Write-Host "Installed. Right-click an image, audio or video file -> 'Convert to'." -ForegroundColor Green
Write-Host "(On Windows 11 it's under 'Show more options', or Shift+Right-click.)"
