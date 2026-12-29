# Kolvolt

[Türkçe](README.md) | **English**

A small Windows app that shows your PS4 controller's battery and presents it to games as an Xbox 360 controller. Works with third-party controllers too.

**[Open the website and try the controller in your browser](https://sefakayask.github.io/Kolvolt/en/)**

![Kolvolt window](docs/screen-en.png)

![Button mapping](docs/buttons-en.png)

## Features

- **Battery level:** Shows each controller separately and notifies you at 20%. Controllers report their battery in steps of 10%.
- **Xbox mode:** Games that ignore PS4 controllers see an Xbox 360 controller. Vibration works too.
- **Light color:** Pick a preset or any color you like. Each controller's color is remembered. The light can also follow the battery, from green to red.
- **Live controller picture:** The button you press, the sticks and your finger on the touchpad show up at once.
- **Button mapping:** Click a button in the picture and pick the Xbox button you want.
- **Stick drift setting:** Stops a character that moves on its own.
- **Touchpad as a mouse:** Move the pointer, tap to click, scroll with two fingers. It switches itself off in full screen games.
- **Settings per game:** A game's own mapping and settings apply while it is in front.
- **Idle turn-off:** Turns off Bluetooth controllers that have not been touched for a while.
- **Update button:** Tells you when a new version is out, then downloads and installs it when you press it.
- **Up to 4 controllers at once**, over Bluetooth or USB.
- **Turkish and English:** Starts in the language of Windows. You can switch at the bottom of the window.

## Requirements

| What | Why | Where |
| --- | --- | --- |
| Windows 10 or 11 (64-bit) | | |
| .NET Framework 4.8 | To run the app | Included in Windows 11 |
| ViGEmBus driver | Only for Xbox mode | [Official page](https://github.com/nefarius/ViGEmBus/releases) |
| HidHide (optional) | For the "Prevent double presses" setting. It is experimental and not yet tried with the real driver | [Official page](https://github.com/nefarius/HidHide/releases) |

If ViGEmBus is missing, Kolvolt tells you and shows a button that opens the download page. Battery and light color work without it. ViGEmBus is no longer developed, but its last version (1.22.0) is still available. The updater in older versions points to an address that now belongs to someone else, so [its developer recommends updating or changing that setting](https://docs.nefarius.at/projects/ViGEm/End-of-Life/).

## Usage

1. Install ViGEmBus.
2. Download `Kolvolt.exe` from **Releases** and run it. No installation needed.
3. Connect your controller over Bluetooth or USB.
4. Start your game after Kolvolt, and keep Kolvolt open while you play.

### Windows warning

Windows may show "Windows protected your PC" the first time. That does not mean a virus was found: the app has no paid signature yet, and Windows does not recognize it because few people have downloaded it. Some antivirus programs may also flag new, unsigned files by mistake.

You can check the file before running it:

- **Download it only from the Releases section of this page.**
- **Compare the fingerprint.** The result of this PowerShell command must match the SHA-256 in the release notes:

  ```powershell
  Get-FileHash .\Kolvolt.exe
  ```

- **Verify where it came from.** GitHub builds 1.0.1 and later from this code and leaves a signed record. Check it with [GitHub CLI](https://cli.github.com):

  ```powershell
  gh attestation verify .\Kolvolt.exe --repo SefaKayaSK/Kolvolt
  ```

- **Or build it yourself.** It takes one command, see [Building](#building).

If you are satisfied, choose **More info** > **Run anyway**. You do not need to turn SmartScreen off.

### Online games

Some anti-cheat systems block virtual controllers. Some games reportedly refuse to start while similar programs such as DS4Windows are running, and there may be a risk of account penalties. Kolvolt is recommended for single-player games. Close it before competitive online games and check the game's rules.

### Button mapping

These are the defaults. You can change all of them on the **Buttons** page.

| PS4 | Xbox |
| --- | --- |
| ✕ ○ □ △ | A B X Y |
| L1 R1 L2 R2 L3 R3 | LB RB LT RT LS RS |
| Share, touchpad press | Back |
| Options | Start |
| PS | Guide |

## Troubleshooting

- **A game registers each press twice:** It also sees the PS4 controller. Install HidHide, turn on **General > Prevent double presses** and restart the game. Kolvolt undoes its changes in HidHide when it closes.
- **Kolvolt closed unexpectedly and no program sees the controller:** Open and close Kolvolt once. If that does not help, unhide the controller in HidHide's own app.
- **A game's own settings do not apply:** The exe you added may be the launcher. Pick the game from the **Add game** list while it is running.
- **The battery level never changes:** Some third-party controllers do not report it correctly. Kolvolt shows what the controller says.
- **The controller acts oddly in another program:** Kolvolt switches Bluetooth controllers to a more detailed data mode. Turn the controller off and on to undo this.

## Building

Nothing to install, it uses the compiler that comes with Windows:

```bat
derle.cmd
```

The tests need ViGEmBus:

```bat
test\derle-test.cmd
test\Test.exe
```

Without the driver, `test\Test.exe protokol` runs only the tests that do not need it.

## Privacy

Kolvolt uses the internet only for new versions: it checks this GitHub page when it starts and once a day, and downloads the new version from here if you press **Update**. It sends nothing about you or your controllers; GitHub sees your IP address, as any website does.

Kolvolt keeps your settings, the names of the games you added and each controller's Bluetooth address in `Kolvolt.ayar` next to the exe. Do not share that file.

## License

[MIT](LICENSE). Kolvolt is an independent project. It is not affiliated with or endorsed by Sony, Microsoft or Nefarius. PlayStation, DualShock and Xbox are trademarks of their owners and are used only to describe compatibility.
