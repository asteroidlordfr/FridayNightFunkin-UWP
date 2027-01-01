using System;
using System.Collections.Generic;
using System.Linq;

namespace FNF
{
    public partial class PlayState
    {
        private const string Tank = "tankmanBattlefield";
        private readonly Dictionary<string, Sprite> props = new Dictionary<string, Sprite>();
        private readonly List<PropData> dancing = new List<PropData>();
        private readonly List<KeyValuePair<int, IThing>> layers = new List<KeyValuePair<int, IThing>>();
        private readonly List<Sprite> lights = new List<Sprite>();
        private Sprite train, car;
        private int lightningBeat, lightningOffset = 8;
        private bool trainMoving, trainFinishing, trainStarted, carReady = true, danceRight;
        private float trainTimer, trainSound;
        private int trainCars = 8, trainCooldown;

        private void Layer(int z, IThing thing) { layers.Add(new KeyValuePair<int, IThing>(z, thing)); }

        private static Sprite MakeProp(PropData p, string grade)
        {
            var s = new Sprite(p.Position[0], p.Position[1]) { Alpha = p.Alpha, Smooth = !p.Pixel };
            if (p.Sheet.StartsWith("#"))
            {
                s.Load("gen/white");
                s.Tint(uint.Parse(p.Sheet.Substring(p.Sheet.Length - 6), System.Globalization.NumberStyles.HexNumber));
                s.ScaleX = p.Scale[0] / s.Width; s.ScaleY = p.Scale[1] / s.Height;
            }
            else
            {
                string sheet = p.Sheet + grade;
                if (p.Anims.Count == 0) s.Load(sheet); else s.SetAtlas(p.Packer ? Assets.Packer(p.Sheet) : Assets.Sparrow(sheet));
                s.ScaleX = p.Scale[0]; s.ScaleY = p.Scale[1];
                s.AddAnims(p.Anims, p.Packer);
            }
            s.UpdateHitbox();
            s.Scroll(p.Scroll[0], p.Scroll[1]);
            if (p.Start != null) s.Play(p.Start);
            return s;
        }

        private static readonly Dictionary<string, string> Grades = new Dictionary<string, string>
        {
            { "mainStageErect", "bf:12,0,7,-23 gf:-9,0,-4,-30 dad:-32,0,-23,-33" },
            { "phillyTrainErect", "bf,gf,dad,train:-26,-16,0,-5" },
            { "limoRideErect", "bf,gf,dad,limoDancer1,limoDancer2,limoDancer3,limoDancer4,limoDancer5,fastCar:-30,-20,0,-30" },
            { "mallXmasErect", "bf,gf,dad,santa:5,20,0,0" },
            { "phillyStreetsErect", "bf,gf,dad:-5,-40,-25,-20" }
        };

        private string GradeOf(string who)
        {
            string all;
            if (!Grades.TryGetValue(stage, out all)) return "";
            foreach (var part in all.Split(' '))
            {
                var p = part.Split(':');
                if (p[0].Split(',').Contains(who)) return "~" + p[1];
            }
            return "";
        }

        private static string Bright(string dark)
        {
            string name = dark.Substring(0, dark.Length - 5);
            return name == "pico" ? "pico-playable" : name;
        }

        private void AddTwin(Character c)
        {
            if (!c.Name.EndsWith("-dark")) return;
            c.Twin = new Character(Bright(c.Name)).Loose();
            c.Twin.FlipX = c.Name == "bf-dark" || c.Name == "pico-dark" ? false : c.FlipX;
        }

        private void BuildStage()
        {
            foreach (var p in layout.Props)
            {
                var s = MakeProp(p, GradeOf(p.Name));
                props[p.Name] = s;
                new SpriteObj(s) { Z = p.Z };
                if (p.DanceEvery > 0) dancing.Add(p);
                Layer(p.Z, s);
            }
            Layer(layout.Girlfriend.Z, gf); Layer(layout.Opponent.Z, dad); Layer(layout.Player.Z, bf);

            props.TryGetValue("train", out train);
            props.TryGetValue("fastCar", out car);
            if (stage == "phillyTrain")
                for (int i = 0; i < 5; i++) { lights.Add(props["lights" + i]); lights[i].Visible = false; }
            if (stage == "schoolEvil") Layer(190, new Trail(dad));
            if (car != null) ResetCar();
            if (stage == Tank) Tankmanstage();
            BuildWeekend();
            StartScripts();
            SortStage();
        }

        private void DanceProps()
        {
            danceRight = !danceRight;
            foreach (var p in dancing)
            {
                if (TotalBeats % p.DanceEvery != 0) continue;
                var s = props[p.Name];
                string end = p.Name == "freaks" && song.Key == "roses" ? "-scared" : "";
                s.Play(!s.HasAnim("danceLeft" + end) ? "idle" + end : (danceRight ? "danceRight" : "danceLeft") + end, true);
            }
        }

        private void UpdateStage(float dt)
        {
            if (stage == Tank) TankMovement(dt);
            foreach (var l in lights) l.Alpha = Math.Max(0, l.Alpha - dt * 1.5f * (float)Conductor.Crochet / 1000);
            if (!trainMoving) return;
            trainSound += dt;
            trainTimer += dt;
            if (trainTimer < 1 / 24f) return;
            trainTimer = 0;
            if (trainSound >= 4.7f) { trainStarted = true; gf.PlayAnim("hairBlow", false, true); }
            if (!trainStarted) return;
            train.X -= 400;
            if (train.X < -2000 && !trainFinishing)
            {
                train.X = -1150;
                if (--trainCars <= 0) trainFinishing = true;
            }
            if (train.X < -4000 && trainFinishing)
            {
                gf.PlayAnim("hairFall", true, true);
                train.X = Game.Width + 200;
                trainMoving = trainFinishing = trainStarted = false;
                trainCars = 8;
            }
        }

        private void ResetCar()
        {
            car.X = -12600; car.Y = Util.Int(140, 250); car.VelX = 0;
            carReady = true;
        }

        private void Lightning()
        {
            props["halloweenBG"].Play("lightning", true);
            lightningBeat = CurBeat;
            lightningOffset = Util.Int(8, 24);
            bf.PlayAnim("scared", true, true);
            gf.PlayAnim("scared", true, true);
        }

        private void StageBeat()
        {
            DanceProps();
            if (abot != null) abot.Play("all", true);
            switch (stage)
            {
                case "phillyStreets": StreetBeat(); break;
                case "limoRide":
                    if (carReady && Util.Chance(10))
                    {
                        Assets.Play("carPass" + Util.Int(0, 1), 0.7f);
                        car.VelX = Util.Int(170, 220) * 60 * 3;
                        carReady = false;
                        After(2, ResetCar);
                    }
                    break;
                case "phillyTrain":
                    if (!trainMoving) trainCooldown++;
                    if (TotalBeats % 4 == 0)
                    {
                        foreach (var l in lights) { l.Visible = false; l.Alpha = 1; }
                        lights[Util.Int(0, 4)].Visible = true;
                    }
                    if (TotalBeats % 8 == 4 && Util.Chance(30) && !trainMoving && trainCooldown > 8)
                    {
                        trainCooldown = Util.Int(-4, 0);
                        trainMoving = true; trainSound = 0;
                        Assets.Play("train_passes");
                    }
                    break;
                case "spookyMansion":
                    if (song.Key == "spookeez" && TotalBeats == 4) Lightning();
                    else if (Util.Chance(10) && CurBeat > lightningBeat + lightningOffset)
                    {
                        Assets.Play("thunder_" + Util.Int(1, 2));
                        Lightning();
                    }
                    break;
            }
        }
    }
}
