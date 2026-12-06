# NightShift

Shuts down or suspends your PC when your Steam and Epic Games downloads finish.

[Türkçe](README.tr.md)

## Download

Get `NightShift.exe` from the [latest release](https://github.com/EmirSungur/NightShift/releases/latest). It needs no installation. It has been tested on Windows 10; Windows 11 should work too.

The executable is not code signed yet, so Windows SmartScreen may show a warning the first time: choose **More info**, then **Run anyway**.

## How to use

1. Start a download in Steam or the Epic Games Launcher.
2. Open NightShift and choose what should happen when the downloads are done: **Shut down** or **Sleep**.
3. Choose the length of the countdown: 1, 3 or 5 minutes.
4. Press **Start** and leave your PC alone.
5. When everything has finished, a countdown window appears. Press **Stop** to cancel, or do nothing and the PC shuts down or sleeps.

The language (Türkçe, English, Deutsch, Русский) can be changed with the button at the top right.

## Features

- Shows the active download with its progress and size, and the downloads waiting in the queue
- Watches Steam and Epic Games downloads together
- Recognizes paused downloads and the verifying and installing steps, which are not finished yet
- Shuts down or suspends the PC after a countdown that you can cancel
- Keeps the PC awake while it is watching

## Good to know

- Shutting down closes open programs by force, so save your work first.
- If the PC goes to sleep, the clock changes or the app freezes during the countdown, the countdown starts over instead of acting without a warning.
- The percentage is an estimate while a download is running. For Epic it is calculated from the size of the game folder and can be misleading when an installed game is being updated.
- Updates that Steam has not queued or has scheduled for later are not counted as pending downloads.

## Uninstall

There is no installer. Delete `NightShift.exe`. The settings are kept in `%LOCALAPPDATA%\NightShift`; delete that folder too if you like.

## Build

Windows and .NET Framework 4 are enough; nothing else needs to be downloaded.

```powershell
powershell -ExecutionPolicy Bypass -File Source\Build.ps1
```

This produces `NightShift.exe` and puts a shortcut on the desktop. Releases are built from this repository's source by GitHub Actions (`.github/workflows/build.yml`).

<a id="gizlilik"></a>

## Privacy

NightShift sends no data over the network and collects no user information. It only reads the local record and log files of Steam and the Epic Games Launcher. The only file it writes is `%LOCALAPPDATA%\NightShift\ayarlar.json`, which stores your choice of action (shut down or sleep), countdown length and language.

## Code signing policy

- The person who writes, reviews and approves the releases: Emir Sungur.
- The published `NightShift.exe` is built from the source code in this repository.
- The program does not install or download anything without the user's explicit consent.

## Other launchers

Only Steam and the Epic Games Launcher are supported at the moment. If you would like another launcher (GOG Galaxy, EA App, Ubisoft Connect, ...), please [open an issue](https://github.com/EmirSungur/NightShift/issues). Each launcher has to be tested with a real download first, because a wrong guess could shut the PC down too early.

## Notes

- NightShift is not affiliated with Valve, Steam or Epic Games.

## License

[MIT](LICENSE)
