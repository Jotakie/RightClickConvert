# RightClickConvert

![RightClickConvert: the "Convert to" submenu in the Windows right-click menu](docs/preview.png)

Convert images, audio and video straight from the Windows right-click menu. Right-click a file, pick **Convert to → MP3** and the converted copy appears next to the original.

- **100% offline & native.** Uses only what ships with Windows: WIC for images, Media Foundation for audio/video, and Microsoft Print to PDF. Nothing to download, no runtime to install.
- **No admin rights.** Installs for the current user only.
- **Tiny.** One small exe, built on your machine from the source in `src/`.

## Supported conversions

| Right-click a… | Convert to |
|---|---|
| **Image:** PNG, JPG/JPEG/JFIF, BMP, GIF, TIFF, ICO, WebP\*, HEIC\* | PNG, JPG, BMP, GIF, TIFF, ICO, **PDF** |
| **Audio:** MP3, WAV, M4A, AAC, WMA, FLAC | MP3, M4A (AAC), WAV, FLAC, WMA |
| **Video:** MP4, M4V, MOV, WMV, AVI, MKV, 3GP | MP4 (H.264), WMV, or **audio only** as MP3 / M4A / WAV |

\* Only when the matching Windows codec is installed (e.g. *WebP Image Extensions*, *HEIF/HEVC Video Extensions* from the Microsoft Store). The same goes for any audio/video codec Windows can't decode.

Details:
- **→ ICO** makes a proper multi-size icon (16, 24, 32, 48, 64, 128, 256 px). Images that aren't square are centered, not stretched.
- **→ JPG / BMP** fill transparent areas with white instead of black.
- **→ PDF** fits the image on one page and turns the page sideways for wide images.
- Audio/video conversions show a small progress window.
- The original file is never overwritten. If `song.mp3` already exists, you get `song (1).mp3`.

## Install

**One line:** paste this into PowerShell.

```powershell
irm https://raw.githubusercontent.com/Jotakie/RightClickConvert/main/web-install.ps1 | iex
```

**Or manually:** download or clone this repo, then double-click **`Install.cmd`**.

On Windows 11 the menu is under **Show more options** (or press **Shift + Right-click**).

## Uninstall

```powershell
irm https://raw.githubusercontent.com/Jotakie/RightClickConvert/main/uninstall.ps1 | iex
```

Or double-click **`Uninstall.cmd`**. Either way, this removes the menu entries and `%LOCALAPPDATA%\RightClickConvert`.

## Command line

```
"%LOCALAPPDATA%\RightClickConvert\RightClickConvert.exe" mp3 "C:\path\video.mp4" "C:\path\other.wav"
```

Formats: `png jpg bmp gif tiff ico pdf mp3 wav m4a wma flac mp4 wmv`

## How it works

- `install.ps1` compiles `src/RightClickConvert.cs` with the C# compiler that ships with .NET Framework 4 (included in Windows 10/11). It references Windows' own WinRT metadata in `System32\WinMetadata`, so no SDK is needed.
- It then adds a cascading menu under `HKCU\Software\Classes\SystemFileAssociations\<ext>\shell`.
- The menu icons come from Windows' own `imageres.dll`.

**Note:** Windows hides classic menu entries when more than 15 files are selected.

## License

MIT
