using System;
using System.Collections.Generic;

namespace FNF
{
    public class Character : Sprite
    {
        public static readonly Dictionary<string, string> Sheets = new Dictionary<string, string>
        {
            { "gf", "GF_assets" },
            { "gf-christmas", "christmas/gfChristmas" },
            { "gf-car", "gfCar" },
            { "gf-pixel", "weeb/gfPixel" },
            { "dad", "DADDY_DEAREST" },
            { "spooky", "spooky_kids_assets" },
            { "mom", "Mom_Assets" },
            { "mom-car", "momCar" },
            { "monster", "Monster_Assets" },
            { "monster-christmas", "christmas/monsterChristmas" },
            { "pico", "Pico_FNF_assetss" },
            { "bf", "BOYFRIEND" },
            { "bf-christmas", "christmas/bfChristmas" },
            { "bf-car", "bfCar" },
            { "bf-pixel", "weeb/bfPixel" },
            { "bf-pixel-dead", "weeb/bfPixelsDEAD" },
            { "senpai", "weeb/senpai" },
            { "senpai-angry", "weeb/senpai" },
            { "spirit", "weeb/spirit" },
            { "parents-christmas", "christmas/mom_dad_christmas_assets" },
            { "gf-tankmen", "gfTankmen" },
            { "pico-speaker", "picoSpeaker" },
            { "tankman", "tankmanCaptain" },
            { "bf-holding-gf", "bfAndGF" },
            { "bf-holding-gf-dead", "bfHoldingGF-DEAD" },
        };

        public static readonly Dictionary<string, Action<Character>> Extra = new Dictionary<string, Action<Character>>();

        public readonly string Name;
        public readonly bool IsPlayer;
        public float HoldTimer;
        private bool danced;
        private readonly Queue<double[]> shots;
        private readonly Dictionary<string, float[]> offsets = new Dictionary<string, float[]>();

        public Character(float x, float y, string name, bool isPlayer = false) : base(x, y)
        {
            Name = name;
            IsPlayer = isPlayer;
            Action<Character> build;
            if (Extra.TryGetValue(name, out build)) { SetAtlas(Assets.Sparrow(Sheets[name])); build(this); }
            switch (name)
            {
                case "gf":
                    SetAtlas(Assets.Sparrow("GF_assets"));
                    AddByPrefix("cheer", "GF Cheer", 24, false);
                    AddByPrefix("singLEFT", "GF left note", 24, false);
                    AddByPrefix("singRIGHT", "GF Right Note", 24, false);
                    AddByPrefix("singUP", "GF Up Note", 24, false);
                    AddByPrefix("singDOWN", "GF Down Note", 24, false);
                    AddByIndices("sad", "gf sad", new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }, 24, false);
                    AddByIndices("danceLeft", "GF Dancing Beat", new[] { 30, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14 }, 24, false);
                    AddByIndices("danceRight", "GF Dancing Beat", new[] { 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29 }, 24, false);
                    AddByIndices("hairBlow", "GF Dancing Beat Hair blowing", new[] { 0, 1, 2, 3 }, 24, true);
                    AddByIndices("hairFall", "GF Dancing Beat Hair Landing", new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 }, 24, false);
                    AddByPrefix("scared", "GF FEAR", 24);
                    AddOffset("cheer");
                    AddOffset("sad", -2, -21);
                    AddOffset("danceLeft", 0, -9);
                    AddOffset("danceRight", 0, -9);
                    AddOffset("singUP", 0, 4);
                    AddOffset("singRIGHT", 0, -20);
                    AddOffset("singLEFT", 0, -19);
                    AddOffset("singDOWN", 0, -20);
                    AddOffset("hairBlow", 45, -8);
                    AddOffset("hairFall", 0, -9);
                    AddOffset("scared", -2, -17);
                    PlayAnim("danceRight");
                    break;
                case "gf-christmas":
                    SetAtlas(Assets.Sparrow("christmas/gfChristmas"));
                    AddByPrefix("cheer", "GF Cheer", 24, false);
                    AddByPrefix("singLEFT", "GF left note", 24, false);
                    AddByPrefix("singRIGHT", "GF Right Note", 24, false);
                    AddByPrefix("singUP", "GF Up Note", 24, false);
                    AddByPrefix("singDOWN", "GF Down Note", 24, false);
                    AddByIndices("sad", "gf sad", new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }, 24, false);
                    AddByIndices("danceLeft", "GF Dancing Beat", new[] { 30, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14 }, 24, false);
                    AddByIndices("danceRight", "GF Dancing Beat", new[] { 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29 }, 24, false);
                    AddByIndices("hairBlow", "GF Dancing Beat Hair blowing", new[] { 0, 1, 2, 3 }, 24, true);
                    AddByIndices("hairFall", "GF Dancing Beat Hair Landing", new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 }, 24, false);
                    AddByPrefix("scared", "GF FEAR", 24);
                    AddOffset("cheer");
                    AddOffset("sad", -2, -21);
                    AddOffset("danceLeft", 0, -9);
                    AddOffset("danceRight", 0, -9);
                    AddOffset("singUP", 0, 4);
                    AddOffset("singRIGHT", 0, -20);
                    AddOffset("singLEFT", 0, -19);
                    AddOffset("singDOWN", 0, -20);
                    AddOffset("hairBlow", 45, -8);
                    AddOffset("hairFall", 0, -9);
                    AddOffset("scared", -2, -17);
                    PlayAnim("danceRight");
                    break;
                case "gf-tankmen":
                    SetAtlas(Assets.Sparrow("gfTankmen"));
                    AddByIndices("sad", "GF Crying at Gunpoint", Util.Range(0, 13), 24, true);
                    AddByIndices("danceLeft", "GF Dancing at Gunpoint", new[] { 30, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14 }, 24, false);
                    AddByIndices("danceRight", "GF Dancing at Gunpoint", Util.Range(15, 15), 24, false);
                    AddOffset("sad", -2, -21);
                    AddOffset("danceLeft", 0, -9);
                    AddOffset("danceRight", 0, -9);
                    PlayAnim("danceRight");
                    break;
                case "pico-speaker":
                    SetAtlas(Assets.Sparrow("picoSpeaker"));
                    for (int i = 1; i <= 4; i++) AddByPrefix("shoot" + i, "Pico shoot " + i, 24, false);
                    AddOffset("shoot1");
                    AddOffset("shoot2", -1, -128);
                    AddOffset("shoot3", 412, -64);
                    AddOffset("shoot4", 439, -19);
                    PlayAnim("shoot1");
                    shots = new Queue<double[]>(Song.PicoNotes());
                    break;
                case "tankman":
                    SetAtlas(Assets.Sparrow("tankmanCaptain"));
                    AddByPrefix("idle", "Tankman Idle Dance", 24, false);
                    AddByPrefix("singLEFT", "Tankman Right Note ", 24, false);
                    AddByPrefix("singRIGHT", "Tankman Note Left ", 24, false);
                    AddByPrefix("singUP", "Tankman UP note ", 24, false);
                    AddByPrefix("singDOWN", "Tankman DOWN note ", 24, false);
                    AddByPrefix("singDOWN-alt", "PRETTY GOOD", 24, false);
                    AddByPrefix("singUP-alt", "TANKMAN UGH", 24, false);
                    AddOffset("idle");
                    AddOffset("singUP", 24, 56);
                    AddOffset("singRIGHT", -1, -7);
                    AddOffset("singLEFT", 100, -14);
                    AddOffset("singDOWN", 98, -90);
                    PlayAnim("idle");
                    FlipX = true;
                    break;
                case "bf-holding-gf":
                    SetAtlas(Assets.Sparrow("bfAndGF"));
                    AddByPrefix("idle", "BF idle dance", 24, false);
                    foreach (var d in new[] { "UP", "LEFT", "RIGHT", "DOWN" })
                    {
                        AddByPrefix("sing" + d, "BF NOTE " + d + "0", 24, false);
                        AddByPrefix("sing" + d + "miss", "BF NOTE " + d + " MISS", 24, false);
                    }
                    AddByPrefix("bfCatch", "BF catches GF", 24, false);
                    AddOffset("idle");
                    AddOffset("singUP", -29, 10);
                    AddOffset("singRIGHT", -41, 23);
                    AddOffset("singLEFT", 12, 7);
                    AddOffset("singDOWN", -10, -10);
                    AddOffset("singUPmiss", -29, 10);
                    AddOffset("singRIGHTmiss", -41, 23);
                    AddOffset("singLEFTmiss", 12, 7);
                    AddOffset("singDOWNmiss", -10, -10);
                    PlayAnim("idle");
                    FlipX = true;
                    break;
                case "bf-holding-gf-dead":
                    SetAtlas(Assets.Sparrow("bfHoldingGF-DEAD"));
                    AddByPrefix("firstDeath", "BF Dies with GF", 24, false);
                    AddByPrefix("deathLoop", "BF Dead with GF Loop", 24, true);
                    AddByPrefix("deathConfirm", "RETRY confirm holding gf", 24, false);
                    AddOffset("firstDeath", 37, 14);
                    AddOffset("deathLoop", 37, -3);
                    AddOffset("deathConfirm", 37, 28);
                    PlayAnim("firstDeath");
                    FlipX = true;
                    break;
                case "gf-car":
                    SetAtlas(Assets.Sparrow("gfCar"));
                    AddByIndices("idleHair", "GF Dancing Beat Hair blowing CAR", new[] { 10, 11, 12, 25, 26, 27 }, 24, true);
                    AddByIndices("singUP", "GF Dancing Beat Hair blowing CAR", new[] { 0 }, 24, false);
                    AddByIndices("danceLeft", "GF Dancing Beat Hair blowing CAR", new[] { 30, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14 }, 24, false);
                    AddByIndices("danceRight", "GF Dancing Beat Hair blowing CAR", new[] { 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29 }, 24, false);
                    AddOffset("danceLeft", 0);
                    AddOffset("danceRight", 0);
                    PlayAnim("danceRight");
                    break;
                case "gf-pixel":
                    SetAtlas(Assets.Sparrow("weeb/gfPixel"));
                    AddByIndices("singUP", "GF IDLE", new[] { 2 }, 24, false);
                    AddByIndices("danceLeft", "GF IDLE", new[] { 30, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14 }, 24, false);
                    AddByIndices("danceRight", "GF IDLE", new[] { 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29 }, 24, false);
                    AddOffset("danceLeft", 0);
                    AddOffset("danceRight", 0);
                    PlayAnim("danceRight");
                    SetSize((int)(Width * 6));
                    UpdateHitbox();
                    Smooth = false;
                    break;
                case "dad":
                    SetAtlas(Assets.Sparrow("DADDY_DEAREST"));
                    AddByPrefix("idle", "Dad idle dance", 24);
                    AddByPrefix("singUP", "Dad Sing Note UP", 24);
                    AddByPrefix("singRIGHT", "Dad Sing Note RIGHT", 24);
                    AddByPrefix("singDOWN", "Dad Sing Note DOWN", 24);
                    AddByPrefix("singLEFT", "Dad Sing Note LEFT", 24);
                    AddOffset("idle");
                    AddOffset("singUP", -6, 50);
                    AddOffset("singRIGHT", 0, 27);
                    AddOffset("singLEFT", -10, 10);
                    AddOffset("singDOWN", 0, -30);
                    PlayAnim("idle");
                    break;
                case "spooky":
                    SetAtlas(Assets.Sparrow("spooky_kids_assets"));
                    AddByPrefix("singUP", "spooky UP NOTE", 24, false);
                    AddByPrefix("singDOWN", "spooky DOWN note", 24, false);
                    AddByPrefix("singLEFT", "note sing left", 24, false);
                    AddByPrefix("singRIGHT", "spooky sing right", 24, false);
                    AddByIndices("danceLeft", "spooky dance idle", new[] { 0, 2, 6 }, 12, false);
                    AddByIndices("danceRight", "spooky dance idle", new[] { 8, 10, 12, 14 }, 12, false);
                    AddOffset("danceLeft");
                    AddOffset("danceRight");
                    AddOffset("singUP", -20, 26);
                    AddOffset("singRIGHT", -130, -14);
                    AddOffset("singLEFT", 130, -10);
                    AddOffset("singDOWN", -50, -130);
                    PlayAnim("danceRight");
                    break;
                case "mom":
                    SetAtlas(Assets.Sparrow("Mom_Assets"));
                    AddByPrefix("idle", "Mom Idle", 24, false);
                    AddByPrefix("singUP", "Mom Up Pose", 24, false);
                    AddByPrefix("singDOWN", "MOM DOWN POSE", 24, false);
                    AddByPrefix("singLEFT", "Mom Left Pose", 24, false);
                    AddByPrefix("singRIGHT", "Mom Pose Left", 24, false);
                    AddOffset("idle");
                    AddOffset("singUP", 14, 71);
                    AddOffset("singRIGHT", 10, -60);
                    AddOffset("singLEFT", 250, -23);
                    AddOffset("singDOWN", 20, -160);
                    PlayAnim("idle");
                    break;
                case "mom-car":
                    SetAtlas(Assets.Sparrow("momCar"));
                    AddByIndices("idleHair", "Mom Idle", Util.Range(10, 4), 24, true);
                    AddByPrefix("idle", "Mom Idle", 24, false);
                    AddByPrefix("singUP", "Mom Up Pose", 24, false);
                    AddByPrefix("singDOWN", "MOM DOWN POSE", 24, false);
                    AddByPrefix("singLEFT", "Mom Left Pose", 24, false);
                    AddByPrefix("singRIGHT", "Mom Pose Left", 24, false);
                    AddOffset("idle");
                    AddOffset("singUP", 14, 71);
                    AddOffset("singRIGHT", 10, -60);
                    AddOffset("singLEFT", 250, -23);
                    AddOffset("singDOWN", 20, -160);
                    PlayAnim("idle");
                    break;
                case "monster":
                    SetAtlas(Assets.Sparrow("Monster_Assets"));
                    AddByPrefix("idle", "monster idle", 24, false);
                    AddByPrefix("singUP", "monster up note", 24, false);
                    AddByPrefix("singDOWN", "monster down", 24, false);
                    AddByPrefix("singLEFT", "Monster left note", 24, false);
                    AddByPrefix("singRIGHT", "Monster Right note", 24, false);
                    AddOffset("idle");
                    AddOffset("singUP", -20, 94);
                    AddOffset("singRIGHT", -51, 30);
                    AddOffset("singLEFT", -30, 20);
                    AddOffset("singDOWN", -50, -80);
                    PlayAnim("idle");
                    break;
                case "monster-christmas":
                    SetAtlas(Assets.Sparrow("christmas/monsterChristmas"));
                    AddByPrefix("idle", "monster idle", 24, false);
                    AddByPrefix("singUP", "monster up note", 24, false);
                    AddByPrefix("singDOWN", "monster down", 24, false);
                    AddByPrefix("singLEFT", "Monster left note", 24, false);
                    AddByPrefix("singRIGHT", "Monster Right note", 24, false);
                    AddOffset("idle");
                    AddOffset("singUP", -20, 50);
                    AddOffset("singRIGHT", -51);
                    AddOffset("singLEFT", -30);
                    AddOffset("singDOWN", -40, -94);
                    PlayAnim("idle");
                    break;
                case "pico":
                    SetAtlas(Assets.Sparrow("Pico_FNF_assetss"));
                    AddByPrefix("idle", "Pico Idle Dance", 24);
                    AddByPrefix("singUP", "pico Up note0", 24, false);
                    AddByPrefix("singDOWN", "Pico Down Note0", 24, false);
                    if (IsPlayer)
                    {
                    AddByPrefix("singLEFT", "Pico NOTE LEFT0", 24, false);
                    AddByPrefix("singRIGHT", "Pico Note Right0", 24, false);
                    AddByPrefix("singRIGHTmiss", "Pico Note Right Miss", 24, false);
                    AddByPrefix("singLEFTmiss", "Pico NOTE LEFT miss", 24, false);
                    }
                    else
                    {
                    AddByPrefix("singLEFT", "Pico Note Right0", 24, false);
                    AddByPrefix("singRIGHT", "Pico NOTE LEFT0", 24, false);
                    AddByPrefix("singRIGHTmiss", "Pico NOTE LEFT miss", 24, false);
                    AddByPrefix("singLEFTmiss", "Pico Note Right Miss", 24, false);
                    }
                    AddByPrefix("singUPmiss", "pico Up note miss", 24);
                    AddByPrefix("singDOWNmiss", "Pico Down Note MISS", 24);
                    AddOffset("idle");
                    AddOffset("singUP", -29, 27);
                    AddOffset("singRIGHT", -68, -7);
                    AddOffset("singLEFT", 65, 9);
                    AddOffset("singDOWN", 200, -70);
                    AddOffset("singUPmiss", -19, 67);
                    AddOffset("singRIGHTmiss", -60, 41);
                    AddOffset("singLEFTmiss", 62, 64);
                    AddOffset("singDOWNmiss", 210, -28);
                    PlayAnim("idle");
                    FlipX = true;
                    break;
                case "bf":
                    SetAtlas(Assets.Sparrow("BOYFRIEND"));
                    AddByPrefix("idle", "BF idle dance", 24, false);
                    AddByPrefix("singUP", "BF NOTE UP0", 24, false);
                    AddByPrefix("singLEFT", "BF NOTE LEFT0", 24, false);
                    AddByPrefix("singRIGHT", "BF NOTE RIGHT0", 24, false);
                    AddByPrefix("singDOWN", "BF NOTE DOWN0", 24, false);
                    AddByPrefix("singUPmiss", "BF NOTE UP MISS", 24, false);
                    AddByPrefix("singLEFTmiss", "BF NOTE LEFT MISS", 24, false);
                    AddByPrefix("singRIGHTmiss", "BF NOTE RIGHT MISS", 24, false);
                    AddByPrefix("singDOWNmiss", "BF NOTE DOWN MISS", 24, false);
                    AddByPrefix("hey", "BF HEY", 24, false);
                    AddByPrefix("firstDeath", "BF dies", 24, false);
                    AddByPrefix("deathLoop", "BF Dead Loop", 24, true);
                    AddByPrefix("deathConfirm", "BF Dead confirm", 24, false);
                    AddByPrefix("scared", "BF idle shaking", 24);
                    AddOffset("idle", -5);
                    AddOffset("singUP", -29, 27);
                    AddOffset("singRIGHT", -38, -7);
                    AddOffset("singLEFT", 12, -6);
                    AddOffset("singDOWN", -10, -50);
                    AddOffset("singUPmiss", -29, 27);
                    AddOffset("singRIGHTmiss", -30, 21);
                    AddOffset("singLEFTmiss", 12, 24);
                    AddOffset("singDOWNmiss", -11, -19);
                    AddOffset("hey", 7, 4);
                    AddOffset("firstDeath", 37, 11);
                    AddOffset("deathLoop", 37, 5);
                    AddOffset("deathConfirm", 37, 69);
                    AddOffset("scared", -4);
                    PlayAnim("idle");
                    FlipX = true;
                    break;
                case "bf-christmas":
                    SetAtlas(Assets.Sparrow("christmas/bfChristmas"));
                    AddByPrefix("idle", "BF idle dance", 24, false);
                    AddByPrefix("singUP", "BF NOTE UP0", 24, false);
                    AddByPrefix("singLEFT", "BF NOTE LEFT0", 24, false);
                    AddByPrefix("singRIGHT", "BF NOTE RIGHT0", 24, false);
                    AddByPrefix("singDOWN", "BF NOTE DOWN0", 24, false);
                    AddByPrefix("singUPmiss", "BF NOTE UP MISS", 24, false);
                    AddByPrefix("singLEFTmiss", "BF NOTE LEFT MISS", 24, false);
                    AddByPrefix("singRIGHTmiss", "BF NOTE RIGHT MISS", 24, false);
                    AddByPrefix("singDOWNmiss", "BF NOTE DOWN MISS", 24, false);
                    AddByPrefix("hey", "BF HEY", 24, false);
                    AddOffset("idle", -5);
                    AddOffset("singUP", -29, 27);
                    AddOffset("singRIGHT", -38, -7);
                    AddOffset("singLEFT", 12, -6);
                    AddOffset("singDOWN", -10, -50);
                    AddOffset("singUPmiss", -29, 27);
                    AddOffset("singRIGHTmiss", -30, 21);
                    AddOffset("singLEFTmiss", 12, 24);
                    AddOffset("singDOWNmiss", -11, -19);
                    AddOffset("hey", 7, 4);
                    PlayAnim("idle");
                    FlipX = true;
                    break;
                case "bf-car":
                    SetAtlas(Assets.Sparrow("bfCar"));
                    AddByIndices("idleHair", "BF idle dance", Util.Range(10, 4), 24, true);
                    AddOffset("idleHair", -5);
                    AddByPrefix("idle", "BF idle dance", 24, false);
                    AddByPrefix("singUP", "BF NOTE UP0", 24, false);
                    AddByPrefix("singLEFT", "BF NOTE LEFT0", 24, false);
                    AddByPrefix("singRIGHT", "BF NOTE RIGHT0", 24, false);
                    AddByPrefix("singDOWN", "BF NOTE DOWN0", 24, false);
                    AddByPrefix("singUPmiss", "BF NOTE UP MISS", 24, false);
                    AddByPrefix("singLEFTmiss", "BF NOTE LEFT MISS", 24, false);
                    AddByPrefix("singRIGHTmiss", "BF NOTE RIGHT MISS", 24, false);
                    AddByPrefix("singDOWNmiss", "BF NOTE DOWN MISS", 24, false);
                    AddOffset("idle", -5);
                    AddOffset("singUP", -29, 27);
                    AddOffset("singRIGHT", -38, -7);
                    AddOffset("singLEFT", 12, -6);
                    AddOffset("singDOWN", -10, -50);
                    AddOffset("singUPmiss", -29, 27);
                    AddOffset("singRIGHTmiss", -30, 21);
                    AddOffset("singLEFTmiss", 12, 24);
                    AddOffset("singDOWNmiss", -11, -19);
                    PlayAnim("idle");
                    FlipX = true;
                    break;
                case "bf-pixel":
                    SetAtlas(Assets.Sparrow("weeb/bfPixel"));
                    AddByPrefix("idle", "BF IDLE", 24, false);
                    AddByPrefix("singUP", "BF UP NOTE", 24, false);
                    AddByPrefix("singLEFT", "BF LEFT NOTE", 24, false);
                    AddByPrefix("singRIGHT", "BF RIGHT NOTE", 24, false);
                    AddByPrefix("singDOWN", "BF DOWN NOTE", 24, false);
                    AddByPrefix("singUPmiss", "BF UP MISS", 24, false);
                    AddByPrefix("singLEFTmiss", "BF LEFT MISS", 24, false);
                    AddByPrefix("singRIGHTmiss", "BF RIGHT MISS", 24, false);
                    AddByPrefix("singDOWNmiss", "BF DOWN MISS", 24, false);
                    AddOffset("idle");
                    AddOffset("singUP");
                    AddOffset("singRIGHT");
                    AddOffset("singLEFT");
                    AddOffset("singDOWN");
                    AddOffset("singUPmiss");
                    AddOffset("singRIGHTmiss");
                    AddOffset("singLEFTmiss");
                    AddOffset("singDOWNmiss");
                    SetSize((int)(Width * 6));
                    UpdateHitbox();
                    PlayAnim("idle");
                    Width -= 100;
                    Height -= 100;
                    Smooth = false;
                    FlipX = true;
                    break;
                case "bf-pixel-dead":
                    SetAtlas(Assets.Sparrow("weeb/bfPixelsDEAD"));
                    AddByPrefix("singUP", "BF Dies pixel", 24, false);
                    AddByPrefix("firstDeath", "BF Dies pixel", 24, false);
                    AddByPrefix("deathLoop", "Retry Loop", 24, true);
                    AddByPrefix("deathConfirm", "RETRY CONFIRM", 24, false);
                    Play("firstDeath");
                    AddOffset("firstDeath");
                    AddOffset("deathLoop", -37);
                    AddOffset("deathConfirm", -37);
                    PlayAnim("firstDeath");
                    SetSize((int)(Width * 6));
                    UpdateHitbox();
                    Smooth = false;
                    FlipX = true;
                    break;
                case "senpai":
                    SetAtlas(Assets.Sparrow("weeb/senpai"));
                    AddByPrefix("idle", "Senpai Idle", 24, false);
                    AddByPrefix("singUP", "SENPAI UP NOTE", 24, false);
                    AddByPrefix("singLEFT", "SENPAI LEFT NOTE", 24, false);
                    AddByPrefix("singRIGHT", "SENPAI RIGHT NOTE", 24, false);
                    AddByPrefix("singDOWN", "SENPAI DOWN NOTE", 24, false);
                    AddOffset("idle");
                    AddOffset("singUP", 5, 37);
                    AddOffset("singRIGHT");
                    AddOffset("singLEFT", 40);
                    AddOffset("singDOWN", 14);
                    PlayAnim("idle");
                    SetSize((int)(Width * 6));
                    UpdateHitbox();
                    Smooth = false;
                    break;
                case "senpai-angry":
                    SetAtlas(Assets.Sparrow("weeb/senpai"));
                    AddByPrefix("idle", "Angry Senpai Idle", 24, false);
                    AddByPrefix("singUP", "Angry Senpai UP NOTE", 24, false);
                    AddByPrefix("singLEFT", "Angry Senpai LEFT NOTE", 24, false);
                    AddByPrefix("singRIGHT", "Angry Senpai RIGHT NOTE", 24, false);
                    AddByPrefix("singDOWN", "Angry Senpai DOWN NOTE", 24, false);
                    AddOffset("idle");
                    AddOffset("singUP", 5, 37);
                    AddOffset("singRIGHT");
                    AddOffset("singLEFT", 40);
                    AddOffset("singDOWN", 14);
                    PlayAnim("idle");
                    SetSize((int)(Width * 6));
                    UpdateHitbox();
                    Smooth = false;
                    break;
                case "spirit":
                    SetAtlas(Assets.Packer("weeb/spirit"));
                    AddByPrefix("idle", "idle spirit_", 24, false);
                    AddByPrefix("singUP", "up_", 24, false);
                    AddByPrefix("singRIGHT", "right_", 24, false);
                    AddByPrefix("singLEFT", "left_", 24, false);
                    AddByPrefix("singDOWN", "spirit down_", 24, false);
                    AddOffset("idle", -220, -280);
                    AddOffset("singUP", -220, -240);
                    AddOffset("singRIGHT", -220, -280);
                    AddOffset("singLEFT", -200, -280);
                    AddOffset("singDOWN", 170, 110);
                    SetSize((int)(Width * 6));
                    UpdateHitbox();
                    PlayAnim("idle");
                    Smooth = false;
                    break;
                case "parents-christmas":
                    SetAtlas(Assets.Sparrow("christmas/mom_dad_christmas_assets"));
                    AddByPrefix("idle", "Parent Christmas Idle", 24, false);
                    AddByPrefix("singUP", "Parent Up Note Dad", 24, false);
                    AddByPrefix("singDOWN", "Parent Down Note Dad", 24, false);
                    AddByPrefix("singLEFT", "Parent Left Note Dad", 24, false);
                    AddByPrefix("singRIGHT", "Parent Right Note Dad", 24, false);
                    AddByPrefix("singUP-alt", "Parent Up Note Mom", 24, false);
                    AddByPrefix("singDOWN-alt", "Parent Down Note Mom", 24, false);
                    AddByPrefix("singLEFT-alt", "Parent Left Note Mom", 24, false);
                    AddByPrefix("singRIGHT-alt", "Parent Right Note Mom", 24, false);
                    AddOffset("idle");
                    AddOffset("singUP", -47, 24);
                    AddOffset("singRIGHT", -1, -23);
                    AddOffset("singLEFT", -30, 16);
                    AddOffset("singDOWN", -31, -29);
                    AddOffset("singUP-alt", -47, 24);
                    AddOffset("singRIGHT-alt", -1, -24);
                    AddOffset("singLEFT-alt", -30, 15);
                    AddOffset("singDOWN-alt", -30, -27);
                    PlayAnim("idle");
                    break;
            }
            Dance();
            if (isPlayer)
            {
                FlipX = !FlipX;
                if (!name.StartsWith("bf"))
                {
                    SwapAnims("singRIGHT", "singLEFT");
                    if (HasAnim("singRIGHTmiss")) SwapAnims("singRIGHTmiss", "singLEFTmiss");
                }
            }
        }

        public void AddOffset(string anim, float x = 0, float y = 0) { offsets[anim] = new[] { x, y }; }

        public bool IsGf { get { return Name.StartsWith("gf"); } }

        public override void Update(float dt)
        {
            if (!IsPlayer)
            {
                if (AnimName.StartsWith("sing")) HoldTimer += dt;
                if (HoldTimer >= Conductor.StepCrochet * (Name == "dad" ? 6.1 : 4) * 0.001) { Dance(); HoldTimer = 0; }
            }
            if (Name.EndsWith("-car") && !AnimName.StartsWith("sing") && AnimFinished) PlayAnim("idleHair");
            if (shots != null) Shoot();
            if (Name == "gf" && AnimName == "hairFall" && AnimFinished) PlayAnim("danceRight");
            base.Update(dt);
        }

        private void Shoot()
        {
            while (shots.Count > 0 && Conductor.SongPosition > shots.Peek()[0])
                PlayAnim("shoot" + ((shots.Dequeue()[1] >= 2 ? 3 : 1) + Util.Int(0, 1)), true);
            if (AnimFinished) PlayAnim(AnimName, true, Math.Max(0, FrameCount - 3));
        }

        public void Dance()
        {
            if (shots != null || (Name == "tankman" && AnimName == "singDOWN-alt")) return;
            if (IsGf || Name == "spooky")
            {
                if (AnimName.StartsWith("hair")) return;
                danced = !danced;
                PlayAnim(danced ? "danceRight" : "danceLeft");
            }
            else PlayAnim("idle");
        }

        public void PlayAnim(string anim, bool force = false, int frame = 0)
        {
            Play(anim, force, frame);
            float[] o;
            if (offsets.TryGetValue(AnimName, out o)) SetOffset(o[0], o[1]); else SetOffset(0, 0);
            if (Name == "gf")
            {
                if (anim == "singLEFT") danced = true;
                else if (anim == "singRIGHT") danced = false;
                else if (anim == "singUP" || anim == "singDOWN") danced = !danced;
            }
        }
    }

    public class Boyfriend : Character
    {
        public bool Stunned;
        public Boyfriend(float x, float y, string name) : base(x, y, name, true) { }

        public override void Update(float dt)
        {
            if (AnimName.StartsWith("sing")) HoldTimer += dt; else HoldTimer = 0;
            if (AnimName.EndsWith("miss") && AnimFinished) PlayAnim("idle", true, 10);
            if (AnimName == "firstDeath" && AnimFinished) PlayAnim("deathLoop");
            base.Update(dt);
        }
    }
}
