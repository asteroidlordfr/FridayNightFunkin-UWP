<div align="center">

# FridayNightFunkin-UWP

![Xbox One](https://img.shields.io/badge/Xbox%20One-107C10?logo=xbox&logoColor=white)
![Xbox Series X|S](https://img.shields.io/badge/Xbox%20Series%20X%7CS-107C10?logo=xbox&logoColor=white)
![C#](https://img.shields.io/badge/C%23-239120?logo=csharp&logoColor=white)
[![Downloads](https://img.shields.io/github/downloads/asteroidlordfr/FridayNightFunkin-UWP/total?style=flat&color=green)](https://github.com/asteroidlordfr/FridayNightFunkin-UWP/releases)
![Stars](https://img.shields.io/github/stars/asteroidlordfr/FridayNightFunkin-UWP?style=flat&color=yellow)

A port of Friday Night Funkin' v0.5.0 (September 2024) to Xbox UWP. Tested on an Xbox One S but has untested Xbox Series X|S support aswell.
Not affiliated with or endorsed by Friday Night Funkin, The Funkin' Crew or ninjamuffin99.

![Title screen](gitimages/TItleScreen.png)

</div>


<p>
  <img src="gitimages/MainMenuv2.png?v=2" alt="Main menu" width="49%">
  <img src="gitimages/StoryMode.png?v=2" alt="Story mode" width="49%">
</p>

---

### Changes

There is some subtle QOL changes that weren't in the original build listed below so you can see whats different: 
- Slightly higher hit window
- Auto song pause if gamepad is disconnected
- Settings inspired from Psych Engine

![Freeplay](gitimages/Freeplayv2.png)

The chart editor and logging in to Newgrounds are not included in this port.

## Disclaimer

This project is AI-assisted, meaning AI was used to assist the code and some is human written.
This is due to there only being one developer, and I am new to making ports and Xbox stuff in general, so this is all new to me.

## Controls

Learn the controls for the game here!
**Notes, menus, select and back can be rebound in the controls settings.**

### Menus

| Action | Button | Key |
| --- | --- | --- |
| Move | Dpad, left joystick | Arrow keys, WASD |
| Select | A | Enter, Space, Z |
| Back | B | Esc, Backspace, X |

### Freeplay

| Action | Button | Key |
| --- | --- | --- |
| Change difficulty | Dpad, left joystick | Left/Right arrows, A/D |
| Change filter | LB/RB | Q/E |
| Favorite song | Y | F |
| Character select | X | Tab |

### In-game

| Action | Button | Key |
| --- | --- | --- |
| Notes | Dpad, left joystick, X/A/Y/B | Arrow keys, WASD |
| Pause | Menu | Enter |
| Next dialogue | A | Space, Z |

Everything except Pause can be rebound in Options > Controls.
This port also has support for a USB keyboard, so you can play on a keyboard to get a closer experience to Friday Night Funkin!

You can also trigger the commercial for the Boyfriend plushie by waiting on the title screen for 90 seconds *or* doing the controller combo, **LB + RB + X + Y** (**Q + E + Tab + F**)

## Building

You need:

- An Xbox with developer mode enabled
- Windows 10/11
- Visual Studio, the UWP workload, and v10.0.26100 of the Windows 11 SDK

After having all of the requirements, simply run ``BUILD.BAT`` and it will compile for you!
**Upon your first build, you will need to be connected to a internet connection for downloading nessecary packages.**

The `.msix` doesn't contain FNF music or gameplay art. The [asset license](https://github.com/FunkinCrew/funkin.assets/blob/main/LICENSE.md) says that content "may not be publicly distributed for free or for profit" by anyone but the copyright owner. In other words, you need to download the assets yourself using the steps provided in this ``README.md`` and then select the assets in the menu on the Xbox.

## Installation

After you have a compiled version of the project, follow the steps below:
- Boot your Xbox in Developer Mode and open the Xbox Device Portal IP in your browser that can be found in your Dev Home
- On the Xbox Device Portal, go to "Home" and under "My games & apps" press the ``Add`` button, select the compiled ``.msix`` on the first page and press next.
- On the Dependencies page, add the appx dependency files in ``\Dependencies\x64`` and then press Deploy.

**Make sure in your Xbox Dev Home you set the game type from "App" to "Game" to ensure that it shows up in your games, and so the game can get more memory to prevent crashes and jittering.**

## Adding the assets

1. Download the assets from [FunkinCrew/funkin.assets, September 2024](https://github.com/FunkinCrew/funkin.assets/tree/c3041be56396cda92f87d071f74d36113ed25e1f) as a zip (from the commit on the hyperlink) and **do not** unzip it
2. In the Xbox Device Portal, go to "File explorer", open ``LocalAppData > FunkinXbox > LocalState`` and upload the zip there. You can also put it on the root of a USB stick/drive.
3. Open the game, pick the zip on the Selection screen and start playing! Keep the zip there, the game reads from it. It gets remembered for next time.

Hold B while the game starts to see the Selection screen again.

## Mods

V-Slice mods made for v0.5.0 work, and even **some** that are made for newer versions.
Dialogue, cutscenes, fonts and most scripts (``.hxc``) are supported. 

Mod shaders are not supported at this time, and currently just get ignored. (The effect doesn't show in game)

1. Upload the mod as a zip to the same place as the assets zip you uploaded before, or in ``LocalState > mods``.
2. Start the game, the main menu shows how many mods are loaded, and the Mods button lets you toggle mods on/off with ease!
3. New weeks and songs can be found at the bottom of the Story Mode / Freeplay menus. Pico Mix songs can only be played in Freeplay while selecting Pico as your character

## Credits

**Friday Night Funkin'** is made by ninjamuffin99, Evilsk8r, PhantomArcade3K, Kawaisprite and more developers. This project has no affiliation with The Funkin Crew, and is fully a fan made project to allow players to play on Xbox.
You can play and support the original game on [itch.io](https://ninja-muffin24.itch.io/funkin).

Built with [MonoGame](https://monogame.net), [NVorbis](https://github.com/NVorbis/NVorbis) and [Json.NET](https://www.newtonsoft.com/json).

All music, art and characters belong to their original creators.