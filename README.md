<div align="center">

# FridayNightFunkin-UWP

![Xbox One](https://img.shields.io/badge/Xbox%20One-107C10?logo=xbox&logoColor=white)
![Xbox Series X|S](https://img.shields.io/badge/Xbox%20Series%20X%7CS-107C10?logo=xbox&logoColor=white)
![C#](https://img.shields.io/badge/C%23-239120?logo=csharp&logoColor=white)
![Stars](https://img.shields.io/github/stars/asteroidlordfr/FridayNightFunkin-UWP?style=flat&color=yellow)

A port of Friday Night Funkin' week 7 (April 2021) to Xbox UWP. Tested on an Xbox One S but has untested Xbox Series X|S support aswell.
Not affiliated with or endorsed by Friday Night Funkin, The Funkin' Crew or ninjamuffin99.

![Title screen](gitimages/TItleScreen.png?v=2)

</div>


<p>
  <img src="gitimages/MainMenu.png?v=2" alt="Main menu" width="49%">
  <img src="gitimages/StoryMode.png?v=2" alt="Story mode" width="49%">
</p>

---

### Changes

There is some subtle QOL changes that weren't in the original build listed below so you can see whats different: 
- Slightly higher hit window
- Auto song pause if gamepad is disconnected
- Settings inspired from Psych Engine

![Freeplay](gitimages/Freeplay.png?v=2)

The chart editor and logging in to Newgrounds are not included in this port.

## Disclaimer
This project is AI-assisted, meaning AI was used to assist the code and some is human written.
This is due to there only being one developer, and I am new to making ports and Xbox stuff in general, so this is all new to me.

## Controls

| Action | Button | Key |
| --- | --- | --- |
| Notes | Dpad, left joystick or X/A/Y/B | Arrow keys or WASD |
| Menus | Dpad or left joystick | Arrow keys or WASD |
| Select | A | Enter, Space or Z |
| Back | B | Esc, Backspace or X |
| Pause | Menu | Enter |

Everything except Pause can be rebound in Options > Controls.
This port also has support for a USB keyboard, so you can play on a keyboard to get a closer experience to Friday Night Funkin!

## Building

You need:

- An Xbox with developer mode enabled
- Windows 10/11
- Visual Studio, the UWP workload, and v10.0.26100 of the Windows 11 SDK
- FNF assets which are not included in this project

Steps:

1. Download the assets from [FunkinCrew/funkin.assets, April 2021](https://github.com/FunkinCrew/funkin.assets/tree/6e5f52f1b4dad2588d64b4af8229a6e90de66ea4) as a zip. (Download it from the commit on the hyperlink)
2. Put `funkin.assets-6e5f52f1b4dad2588d64b4af8229a6e90de66ea4.zip` in your Downloads folder but **do not** rename or unzip it
3. Run `BUILD.bat`, it unpacks the assets and builds the game for you.

## Installation

After you have a compiled version of the project, follow the steps below:
- Boot your Xbox in Developer Mode and open the Xbox Device Portal IP in your browser that can be found in your Dev Home
- On the Xbox Device Portal, go to "Home" and under "My games & apps" press the ``Add`` button, select the compiled ``.msix.`` on the first page and press next.
- On the Dependencies page, add the appx files in ``\Dependencies\x64`` in your build, press Deploy and start playing!

**Make sure in your Xbox Dev Home you set the game type from "App" to "Game" to ensure that it shows up in your games, and so the game can get more memory to prevent crashes and jittering.**

We don't share a pre-compiled `.msix` because it would contain FNF music and art. The [asset license](https://github.com/FunkinCrew/funkin.assets/blob/main/LICENSE.md) says that content "may not be publicly distributed for free or for profit" by anyone but the copyright owner. In other words, you need to download the assets yourself and build the game using the steps provided in this ``README.md``.

## Credits

**Friday Night Funkin'** is made by ninjamuffin99, Evilsk8r, PhantomArcade3K, Kawaisprite and more developers. This project has no affiliation with The Funkin Crew, and is fully a fan made project to allow players to play on Xbox.
You can play and support the original game on [itch.io](https://ninja-muffin24.itch.io/funkin).

Built with [MonoGame](https://monogame.net), [NVorbis](https://github.com/NVorbis/NVorbis) and [Json.NET](https://www.newtonsoft.com/json).

All music, art and characters belong to their original creators.
