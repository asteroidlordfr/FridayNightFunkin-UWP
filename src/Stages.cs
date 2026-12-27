using System;
using System.Collections.Generic;
using System.Linq;

namespace FNF
{
    public class DancerSprite : Sprite
    {
        private bool right;
        public DancerSprite(float x, float y, string sheet, string prefix, int leftCount) : base(x, y)
        {
            SetAtlas(Assets.Sparrow(sheet));
            AddByIndices("danceLeft", prefix, Util.Range(0, leftCount));
            AddByIndices("danceRight", prefix, Util.Range(15, 15));
            Play("danceLeft");
        }
        public void Dance() { right = !right; Play(right ? "danceRight" : "danceLeft", true); }
    }

    public partial class PlayState
    {
        private Sprite halloween, train, limo, car, upperBoppers, bottomBoppers, santa;
        private DancerSprite girls;
        private readonly List<Sprite> lights = new List<Sprite>();
        private readonly List<DancerSprite> dancers = new List<DancerSprite>();
        private int lightningBeat, lightningOffset = 8;
        private bool trainMoving, trainFinishing, trainStarted, carReady = true;
        private float trainTimer, trainSound;
        private int trainCars = 8, trainCooldown;

        protected virtual IEnumerable<string> StageImages()
        {
            switch (stage)
            {
                case "spooky": return new[] { "halloween_bg" };
                case "philly": return new[] { "philly/sky", "philly/city", "philly/win0", "philly/win1", "philly/win2", "philly/win3", "philly/win4", "philly/behindTrain", "philly/train", "philly/street" };
                case "limo": return new[] { "limo/limoSunset", "limo/bgLimo", "limo/limoDancer", "limo/limoDrive", "limo/fastCarLol" };
                case "mall": return new[] { "christmas/bgWalls", "christmas/upperBop", "christmas/bgEscalator", "christmas/christmasTree", "christmas/bottomBop", "christmas/fgSnow", "christmas/santa" };
                case "mallEvil": return new[] { "christmas/evilBG", "christmas/evilTree", "christmas/evilSnow" };
                case "school": return new[] { "weeb/weebSky", "weeb/weebSchool", "weeb/weebStreet", "weeb/weebTreesBack", "weeb/weebTrees", "weeb/petals", "weeb/bgFreaks" };
                case "tank": return TankImages.Concat(song.Key == "stress" ? new[] { "tankmanKilled1" } : new string[0]).Select(s => "week7/" + s);
                case "schoolEvil": return new[] { "weeb/animatedEvilSchool" };
                default: return new[] { "stageback", "stagefront", "stagecurtains" };
            }
        }

        protected Sprite Put(Sprite s) { World.Add(s); return s; }
        private static Sprite Animated(float x, float y, string sheet) { var s = new Sprite(x, y); s.SetAtlas(Assets.Sparrow(sheet)); return s; }

        protected virtual void BuildStage()
        {
            switch (stage)
            {
                case "tank": Tankmanstage(); break;

                case "spooky":
                    halloween = Put(Animated(-200, -100, "halloween_bg"));
                    halloween.AddByPrefix("idle", "halloweem bg0").AddByPrefix("lightning", "halloweem bg lightning strike", 24, false);
                    halloween.Play("idle");
                    break;

                case "philly":
                    Put(new Sprite(-100, 0, "philly/sky").Scroll(0.1f));
                    var city = Put(new Sprite(-10, 0, "philly/city").Scroll(0.3f).Resize(0.85f));
                    for (int i = 0; i < 5; i++)
                    {
                        var l = Put(new Sprite(city.X, 0, "philly/win" + i).Scroll(0.3f).Resize(0.85f));
                        l.Visible = false;
                        lights.Add(l);
                    }
                    Put(new Sprite(-40, 50, "philly/behindTrain"));
                    train = Put(new Sprite(2000, 360, "philly/train"));
                    Put(new Sprite(-40, 50, "philly/street"));
                    break;

                case "limo":
                    defaultZoom = 0.90f;
                    Put(new Sprite(-120, -50, "limo/limoSunset").Scroll(0.1f));
                    Put(Animated(-200, 480, "limo/bgLimo").Scroll(0.4f).AddByPrefix("drive", "background limo pink", 24)).Play("drive");
                    for (int i = 0; i < 5; i++)
                    {
                        var d = new DancerSprite(370 * i + 130, 80, "limo/limoDancer", "bg dancer sketch PINK", 15);
                        d.Scroll(0.4f);
                        dancers.Add(d);
                        Put(d);
                    }
                    limo = Animated(-120, 550, "limo/limoDrive").AddByPrefix("drive", "Limo stage", 24);
                    limo.Play("drive");
                    car = new Sprite(-300, 160, "limo/fastCarLol");
                    break;

                case "mall":
                    defaultZoom = 0.80f;
                    Put(new Sprite(-1000, -500, "christmas/bgWalls").Scroll(0.2f).Resize(0.8f));
                    upperBoppers = Put(Animated(-240, -90, "christmas/upperBop").AddByPrefix("bop", "Upper Crowd Bob", 24, false).Scroll(0.33f).Resize(0.85f));
                    Put(new Sprite(-1100, -600, "christmas/bgEscalator").Scroll(0.3f).Resize(0.9f));
                    Put(new Sprite(370, -250, "christmas/christmasTree").Scroll(0.4f));
                    bottomBoppers = Put(Animated(-300, 140, "christmas/bottomBop").AddByPrefix("bop", "Bottom Level Boppers", 24, false).Scroll(0.9f));
                    Put(new Sprite(-600, 700, "christmas/fgSnow"));
                    santa = Put(Animated(-840, 150, "christmas/santa").AddByPrefix("idle", "santa idle in fear", 24, false));
                    break;

                case "mallEvil":
                    Put(new Sprite(-400, -500, "christmas/evilBG").Scroll(0.2f).Resize(0.8f));
                    Put(new Sprite(300, -300, "christmas/evilTree").Scroll(0.2f));
                    Put(new Sprite(-200, 700, "christmas/evilSnow"));
                    break;

                case "school":
                    var sky = Put(new Sprite(0, 0, "weeb/weebSky").Scroll(0.1f));
                    int wide = (int)(sky.Width * 6);
                    var parts = new List<Sprite> { sky };
                    parts.Add(Put(new Sprite(-200, 0, "weeb/weebSchool").Scroll(0.6f, 0.9f)));
                    parts.Add(Put(new Sprite(-200, 0, "weeb/weebStreet").Scroll(0.95f)));
                    var back = Put(new Sprite(-30, 130, "weeb/weebTreesBack").Scroll(0.9f));
                    var trees = new Sprite(-580, -800).Scroll(0.85f);
                    trees.SetAtlas(Assets.Packer("weeb/weebTrees"));
                    trees.AddFrames("loop", Util.Range(0, 19), 12).Play("loop");
                    Put(trees);
                    var petals = Put(Animated(-200, -40, "weeb/petals").AddByPrefix("leaves", "PETALS ALL", 24).Scroll(0.85f));
                    petals.Play("leaves");
                    parts.Add(petals);
                    foreach (var p in parts) p.SetSize(wide);
                    trees.SetSize((int)(wide * 1.4));
                    back.SetSize((int)(wide * 0.8));
                    parts.Add(trees); parts.Add(back);
                    foreach (var p in parts) { p.UpdateHitbox(); p.Smooth = false; }
                    girls = new DancerSprite(-100, 190, "weeb/bgFreaks", song.Key == "roses" ? "BG fangirls dissuaded" : "BG girls group", 14);
                    girls.Scroll(0.9f).Resize(6);
                    girls.Smooth = false;
                    Put(girls);
                    break;

                case "schoolEvil":
                    var evil = Put(Animated(400, 200, "weeb/animatedEvilSchool").AddByPrefix("idle", "background 2", 24).Scroll(0.8f, 0.9f));
                    evil.Play("idle");
                    evil.ScaleX = evil.ScaleY = 6;
                    evil.Smooth = false;
                    break;

                default:
                    defaultZoom = 0.9f;
                    Put(new Sprite(-600, -200, "stageback").Scroll(0.9f));
                    Put(new Sprite(-650, 600, "stagefront").Scroll(0.9f).Resize(1.1f));
                    Put(new Sprite(-500, -300, "stagecurtains").Scroll(1.3f).Resize(0.9f));
                    break;
            }
        }

        private void UpdateStage(float dt)
        {
            if (stage == "tank") TankMovement(dt);
            foreach (var l in lights) l.Alpha = Math.Max(0, l.Alpha - dt * 1.5f * (float)Conductor.Crochet / 1000);
            if (!trainMoving) return;
            trainSound += dt;
            trainTimer += dt;
            if (trainTimer < 1 / 24f) return;
            trainTimer = 0;
            if (trainSound >= 4.7f) { trainStarted = true; gf.PlayAnim("hairBlow"); }
            if (!trainStarted) return;
            train.X -= 400;
            if (train.X < -2000 && !trainFinishing)
            {
                train.X = -1150;
                if (--trainCars <= 0) trainFinishing = true;
            }
            if (train.X < -4000 && trainFinishing)
            {
                gf.PlayAnim("hairFall");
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

        private void StageBeat()
        {
            switch (stage)
            {
                case "tank": TankBeat(); break;
                case "school": girls.Dance(); break;
                case "mall":
                    upperBoppers.Play("bop", true); bottomBoppers.Play("bop", true); santa.Play("idle", true);
                    break;
                case "limo":
                    foreach (var d in dancers) d.Dance();
                    if (carReady && Util.Chance(10))
                    {
                        Assets.Play("carPass" + Util.Int(0, 1), 0.7f);
                        car.VelX = Util.Int(170, 220) * 60 * 3;
                        carReady = false;
                        After(2, ResetCar);
                    }
                    break;
                case "philly":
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
                case "spooky":
                    if (Util.Chance(10) && CurBeat > lightningBeat + lightningOffset)
                    {
                        Assets.Play("thunder_" + Util.Int(1, 2));
                        halloween.Play("lightning");
                        lightningBeat = CurBeat;
                        lightningOffset = Util.Int(8, 24);
                        bf.PlayAnim("scared", true);
                        gf.PlayAnim("scared", true);
                    }
                    break;
            }
        }
    }
}
