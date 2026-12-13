using System;
using System.Collections.Generic;
using UnityEngine;

namespace SolsticeSprint
{
    public sealed partial class SprintGame : MonoBehaviour
    {
        const int SectionLength = 150;
        const int SeasonLength = 300;
        const int FullGemMask = 127;
        const string UnlockKey = "SolsticeSprint.AuroraUnlocked";

        static readonly string[] SeasonNames = { "Springwake", "Suncrest", "Copperfall", "Frostline", "The Aurora Vault" };
        static readonly Color[] Skies = { Hex("89DCD0"), Hex("85C7F6"), Hex("F5B28C"), Hex("AABBEF"), Hex("322E65") };
        static readonly Color[] Land = { Hex("236554"), Hex("39666D"), Hex("793D48"), Hex("415985"), Hex("39376A") };
        static readonly Color[] Rims = { Hex("9FE17D"), Hex("F8D06A"), Hex("F89658"), Hex("DBF6FF"), Hex("8DEBDC") };
        static readonly Color[] Gems = { Hex("FA6F92"), Hex("A8FC79"), Hex("FFC768"), Hex("61DEFA"), Hex("FF9661"), Hex("CC93FF"), Hex("82B2FF") };

        // These are measured from the start of each season. (Gem season, ledge indexes.)
        static readonly int[,] GemRoutes = {
            { 0, 0, 1, 2 }, { 0, 3, 4, 5 }, { 1, 0, 2, 4 },
            { 2, 0, 1, 2 }, { 2, 3, 4, 5 }, { 3, 0, 1, 2 }, { 3, 3, 4, 5 }
        };
        // Each group contains six optional high routes per season.
        static readonly int[,] Ledges = {
            { 15, 33, 50, 83, 106, 132 }, { 17, 39, 57, 86, 111, 135 },
            { 15, 37, 55, 81, 109, 132 }, { 17, 41, 59, 87, 113, 135 },
            { 12, 28, 47, 68, 88, 105 }
        };
        static readonly int[,] Gaps = { { 43, 95, 121 }, { 32, 72, 119 }, { 29, 68, 119 }, { 32, 75, 122 }, { 23, 62, 97 } };

        enum Kind { Coin, Gem, Enemy, Spring, Gate }

        sealed class Item
        {
            public Kind Kind;
            public Vector2 Home;
            public Transform Art;
            public int Index;
            public bool Active = true;
        }

        readonly struct Surface
        {
            public readonly float Left, Right, Top;
            public Surface(float left, float right, float top) { Left = left; Right = right; Top = top; }
        }

        readonly List<Surface> surfaces = new List<Surface>();
        readonly List<Item> items = new List<Item>();
        readonly List<Transform> scenery = new List<Transform>();
        readonly Dictionary<int, Sprite> sprites = new Dictionary<int, Sprite>();

        Transform world, runner, body, glow;
        Camera view;
        AudioSource sound;
        AudioClip coinSound, gemSound;
        Texture2D white;
        Vector2 position, velocity;
        float elapsed, checkpoint, invulnerable, jumpBuffer, grace, finishX, facing;
        int coins, enemies, falls, score, timePoints, season;
        bool bonus, grounded, jumpHeld;

        void Awake()
        {
            Application.targetFrameRate = 60;
            view = GetComponent<Camera>();
            if (!view) view = gameObject.AddComponent<Camera>();
            view.orthographic = true;
            view.orthographicSize = 7.6f;
            view.clearFlags = CameraClearFlags.SolidColor;
            if (!GetComponent<AudioListener>()) gameObject.AddComponent<AudioListener>();
            sound = gameObject.AddComponent<AudioSource>();
            sound.volume = 1f;
            white = Texture2D.whiteTexture;
            LoadMedia();
            MainMenu();
        }

        void Build(bool vault)
        {
            if (world)
            {
                world.gameObject.SetActive(false);
                Destroy(world.gameObject);
            }
            world = new GameObject(vault ? "Aurora Vault" : "Four Seasons").transform;
            surfaces.Clear();
            items.Clear();
            scenery.Clear();
            hazards.Clear();
            water.Clear();
            bonus = vault;
            grounded = jumpHeld = false;
            super = boosting = false;
            powerTime = 0;
            attackTime = 0;
            checkpoint = 3;
            position = new Vector2(checkpoint, vault ? 1.15f : .55f);
            velocity = Vector2.zero;
            elapsed = invulnerable = jumpBuffer = grace = 0;
            coins = collectedCoins = enemies = falls = score = timePoints = 0;
            season = vault ? 4 : 0;
            facing = 1;
            finishX = vault ? VaultLength : SeasonLength * 4 - 5;
            if (vault) MakeTunnel();
            else
            {
                for (int i = 0; i < 4; i++)
                {
                    MakeSection(i, i * SeasonLength, SectionLength, false);
                    MakeSection(i, i * SeasonLength + SectionLength, SectionLength, true);
                }
                var random = new System.Random();
                for (int i = 0; i < Gems.Length; i++)
                {
                    int section = GemRoutes[i, 0];
                    int ledge = GemRoutes[i, random.Next(1, 4)];
                    float x = section * SeasonLength + random.Next(2) * SectionLength + Ledges[section, ledge];
                    AddItem(Kind.Gem, x, LedgeHeight(section, ledge) + .94f, i);
                }
            }
            if (!vault) AddItem(Kind.Gate, finishX, 1.5f);
            runner = new GameObject("Sanic").transform;
            runner.SetParent(world);
            body = new GameObject("Runner art").transform;
            body.SetParent(runner, false);
            glow = Shape(body, "Boost aura", Vector2.zero, new Vector2(1.8f, 1.8f), Hex("FFDD53", .48f), 8, 1);
            glow.gameObject.SetActive(false);
            sanic = Character("Sanic", normalArt);
            superSanic = Character("SuperSanic", flyingArt);
            if (superMaterial) superSanic.sharedMaterial = superMaterial;
            DrawRunner();
            MoveCamera(true);
        }

        static float LedgeHeight(int section, int ledge) => 2.15f + ((section + ledge) % 3) * .44f;

        void MakeSection(int section, int origin, int length, bool extended)
        {
            MakeScenery(section, origin, length);
            float left = origin;
            for (int i = 0; i < 3; i++)
            {
                float gap = origin + Gaps[section, i];
                Platform(section, left, gap, 0, 2.8f);
                float gapWidth = extended ? 8.4f : 7f;
                if (i != 1 || extended) AddWater(section, gap, gap + gapWidth);
                else Platform(section, gap + 1.65f, gap + 4.4f, -.55f, .65f);
                AddItem(Kind.Spring, gap - 2.2f, .28f);
                for (int c = 0; c < 4; c++) AddItem(Kind.Coin, gap + c * 2.05f, 1.65f + Mathf.Sin(c * 1.05f) * .72f);
                left = gap + gapWidth;
            }
            Platform(section, left, origin + length, 0, 2.8f);
            AddSpikes(section, origin + 21, extended ? 5 : 3);
            AddSpikes(section, origin + 140, extended ? 6 : 3);
            if (extended)
            {
                Platform(section, origin + 23, origin + 29, 1.55f, .49f);
                Platform(section, origin + 141, origin + 148, 1.55f, .49f);
            }
            for (int i = 0; i < 6; i++)
            {
                float x = origin + Ledges[section, i];
                float y = LedgeHeight(section, i);
                Platform(section, x - 4.8f, x + 4.8f, y, .58f);
                for (int c = -2; c <= 2; c++)
                    if (c != 0) AddItem(Kind.Coin, x + c * 1.35f, y + .65f);
            }
            for (int x = 8; x < length - 7; x += 4)
            {
                bool overGap = false;
                for (int i = 0; i < 3; i++)
                    overGap |= x >= Gaps[section, i] - 2 && x <= Gaps[section, i] + 9;
                if (!overGap) AddItem(Kind.Coin, origin + x, .63f);
            }
            for (int x = 13; x < length - 13; x += 12)
            {
                bool nearGap = false;
                for (int i = 0; i < 3; i++)
                    nearGap |= x > Gaps[section, i] - 5 && x < Gaps[section, i] + 12;
                if (!nearGap) AddItem(Kind.Enemy, origin + x, .42f, x);
            }
        }

        void Platform(int section, float left, float right, float top, float depth)
        {
            surfaces.Add(new Surface(left, right, top));
            float mid = (left + right) * .5f;
            float width = right - left;
            Shape(world, "Platform", new Vector2(mid, top - depth * .5f), new Vector2(width, depth), Land[section], 0, 0);
            Shape(world, "Platform rim", new Vector2(mid, top - .11f), new Vector2(width, .22f), Rims[section], 1, 0);
            if (depth < 2) return;
            Color strata = Color.Lerp(Land[section], Rims[section], .22f);
            Shape(world, "Strata", new Vector2(mid, top - .47f), new Vector2(width, .08f), strata, 1, 0);
            for (float x = left + 1; x < right - 1; x += 2.9f)
                Shape(world, "Stone detail", new Vector2(x, top - 1.05f - Mathf.Abs(Mathf.Sin(x)) * 1.05f),
                    new Vector2(.68f, .25f), strata, 1, 2);
        }

        void MakeScenery(int section, int origin, int length)
        {
            var root = new GameObject(SeasonNames[section] + " scenery").transform;
            root.SetParent(world);
            scenery.Add(root);
            var random = new System.Random(1913 + origin + section);
            Color far = Color.Lerp(Skies[section], Land[section], .29f);
            Color near = Color.Lerp(Skies[section], Land[section], .51f);
            for (int x = -22; x < length + 24; x += 13)
            {
                float height = 6 + random.Next(2, 9);
                Shape(root, "Distant ridge", new Vector2(origin + x, height / 2 - 4), new Vector2(31, height), far, -8, 3);
                Shape(root, "Near ridge", new Vector2(origin + x + 5, -.6f), new Vector2(17, 6 + random.Next(4)), near, -7, 3);
            }
            for (int x = 3; x < length; x += 7)
            {
                float height = 1.7f + (float)random.NextDouble() * 2.7f;
                float wx = origin + x;
                if (section == 4)
                {
                    Shape(root, "Crystal spire", new Vector2(wx, height * .36f), new Vector2(1.1f, height), near, -5, 2);
                    continue;
                }
                Shape(root, "Tree trunk", new Vector2(wx, .55f), new Vector2(.21f, 1.9f), Land[section], -5, 0);
                Color canopy = Color.Lerp(Rims[section], Land[section], .30f);
                Shape(root, "Canopy", new Vector2(wx, height * .48f + .3f), new Vector2(height * .66f, height), canopy, -4, section == 3 ? 3 : 1);
            }
            for (int x = 5; x < length; x += 5)
                for (int tuft = 0; tuft < 3; tuft++)
                {
                    float stem = .22f + (float)random.NextDouble() * .36f;
                    Shape(root, "Seasonal foliage", new Vector2(origin + x + tuft * .35f, stem / 2),
                        new Vector2(.2f, stem), Rims[section], -2, section == 3 ? 2 : 1);
                }
            for (int x = 4; x < length; x += 8)
            {
                float y = 7 + random.Next(5);
                Shape(root, "Sky detail", new Vector2(origin + x, y), section == 4 ? new Vector2(.14f, .14f) :
                    new Vector2(3.7f, .28f), Color.Lerp(Skies[section], Color.white, .48f), -9, 1);
            }
        }

        void AddItem(Kind kind, float x, float y, int index = 0)
        {
            var art = new GameObject(kind == Kind.Gem ? $"Solstice Gem {index + 1}" : kind.ToString()).transform;
            art.SetParent(world);
            art.position = new Vector2(x, y);
            items.Add(new Item { Kind = kind, Home = new Vector2(x, y), Art = art, Index = index });
            switch (kind)
            {
                case Kind.Coin:
                    Shape(art, "Coin edge", Vector2.zero, new Vector2(.49f, .58f), Hex("C97A37"), 4, 1);
                    Shape(art, "Coin face", new Vector2(-.035f, .025f), new Vector2(.36f, .47f), Hex("FFDA68"), 5, 1);
                    Shape(art, "Shine", new Vector2(-.10f, .09f), new Vector2(.06f, .19f), Hex("FFF4C2"), 6, 1);
                    break;
                case Kind.Gem:
                    Shape(art, "Gem aura", Vector2.zero, new Vector2(1.18f, 1.18f), new Color(1, 1, 1, .35f), 4, 1);
                    Shape(art, "Gem", Vector2.zero, new Vector2(.77f, 1.03f), Gems[index], 5, 2);
                    Shape(art, "Gem facet", new Vector2(-.07f, .15f), new Vector2(.24f, .39f), Color.Lerp(Gems[index], Color.white, .65f), 6, 2);
                    break;
                case Kind.Enemy:
                    Shape(art, "Drone shell", Vector2.zero, new Vector2(1.17f, .77f), Hex("692F4B"), 5, 1);
                    Shape(art, "Drone eyes", new Vector2(0, .05f), new Vector2(.65f, .18f), Hex("FF8B85"), 6, 0);
                    Shape(art, "Drone foot", new Vector2(-.28f, -.31f), new Vector2(.22f, .16f), Hex("292442"), 4, 0);
                    Shape(art, "Drone foot", new Vector2(.28f, -.31f), new Vector2(.22f, .16f), Hex("292442"), 4, 0);
                    break;
                case Kind.Spring:
                    Shape(art, "Coil", new Vector2(0, -.1f), new Vector2(.55f, .32f), Hex("F1E5D5"), 4, 0);
                    Shape(art, "Spring pad", new Vector2(0, .08f), new Vector2(1.0f, .23f), Hex("FF8E66"), 5, 0);
                    break;
                case Kind.Gate:
                    Shape(art, "Gate frame", Vector2.zero, new Vector2(2.65f, 3.75f), Hex("30345C"), 4, 2);
                    Shape(art, "Gate light", Vector2.zero, new Vector2(2.36f, 3.37f), Hex("A1FFE3"), 5, 2);
                    Shape(art, "Gate center", Vector2.zero, new Vector2(1.78f, 2.75f), Hex("4B8499"), 6, 2);
                    break;
            }
        }

        Transform Shape(Transform parent, string name, Vector2 at, Vector2 size, Color color, int order, int shape)
        {
            if (!sprites.TryGetValue(shape, out Sprite sprite))
            {
                const int resolution = 64;
                var texture = new Texture2D(resolution, resolution) { filterMode = FilterMode.Bilinear, name = "Shape " + shape };
                var pixels = new Color[resolution * resolution];
                for (int y = 0; y < resolution; y++)
                    for (int x = 0; x < resolution; x++)
                    {
                        float u = (x + .5f) / resolution * 2 - 1;
                        float v = (y + .5f) / resolution * 2 - 1;
                        float edge = shape == 1 ? 1 - Mathf.Sqrt(u * u + v * v) :
                            shape == 2 ? 1 - Mathf.Abs(u) - Mathf.Abs(v) :
                            shape == 3 ? (1 - v) * .5f - Mathf.Abs(u) : 1;
                        pixels[y * resolution + x] = new Color(1, 1, 1, Mathf.Clamp01(edge * resolution * .5f));
                    }
                texture.SetPixels(pixels);
                texture.Apply();
                sprite = Sprite.Create(texture, new Rect(0, 0, resolution, resolution), new Vector2(.5f, .5f), resolution);
                sprites.Add(shape, sprite);
            }
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = at;
            obj.transform.localScale = size;
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = order;
            return obj.transform;
        }

        void Update()
        {
            CheckMusic();
            if (exitPending)
            {
                if (Time.realtimeSinceStartup >= exitAt) Quit();
                return;
            }
            if (page == ScreenPage.Menu && Input.GetKeyDown(KeyCode.Return)) StartCourse(false);
            if (page == ScreenPage.Menu && emeralds == FullGemMask && Input.GetKeyDown(KeyCode.B)) StartCourse(true);
            if ((page == ScreenPage.Run || page == ScreenPage.Pause) && Input.GetKeyDown(KeyCode.Escape))
                SetPage(page == ScreenPage.Run ? ScreenPage.Pause : ScreenPage.Run);
            if ((page == ScreenPage.Run || page == ScreenPage.Pause || page == ScreenPage.GameOver) &&
                Input.GetKeyDown(KeyCode.R)) { StartCourse(bonus); return; }
            if (page != ScreenPage.Run) return;
            elapsed += Time.deltaTime;
            if (Input.GetKeyDown(KeyCode.T)) ToggleSuper();
            if (bonus) return;
            if (Input.GetKeyDown(KeyCode.X) && attackTime <= -.2f)
            {
                attackTime = .22f;
                Effect(attackSound);
            }
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
                jumpBuffer = .15f;
            jumpHeld = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
        }

        void FixedUpdate()
        {
            if (page != ScreenPage.Run) return;
            float horizontal = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0)
                - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
            float vertical = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0)
                - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0);
            bool boostHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            StepRun(Time.fixedDeltaTime, horizontal, vertical, boostHeld);
        }

        void StepRun(float dt, float horizontal, float vertical, bool boostHeld)
        {
            UpdatePower(dt, boostHeld && horizontal != 0);
            if (horizontal != 0) facing = horizontal;
            if (bonus)
            {
                Fly(dt, horizontal, vertical);
                return;
            }

            attackTime -= dt;
            invulnerable -= dt;
            jumpBuffer -= dt;
            if (super)
            {
                jumpBuffer = grace = 0;
                FlightVelocity(dt, horizontal, vertical, 16f, 24f);
            }
            else
            {
                grace = grounded ? .11f : grace - dt;
                float target = horizontal * (boosting ? 24f : 16f);
                float acceleration = boosting ? 55f : horizontal == 0 ? (grounded ? 17f : 6f) : (grounded ? 29f : 23f);
                velocity.x = Mathf.MoveTowards(velocity.x, target, acceleration * dt);
                if (jumpBuffer > 0 && grace > 0)
                {
                    velocity.y = 14.9f;
                    grounded = false;
                    grace = jumpBuffer = 0;
                }
                velocity.y = Mathf.Max(-24, velocity.y - (velocity.y > 0 && !jumpHeld ? 45 : 28) * dt);
            }
            Vector2 next = position + velocity * dt;
            next.x = Mathf.Clamp(next.x, .45f, finishX + 4);
            if (super && next.y > 9f)
            {
                next.y = 9f;
                velocity.y = 0;
            }
            grounded = false;
            if (velocity.y <= 0)
            {
                float landing = float.NegativeInfinity;
                foreach (Surface surface in surfaces)
                    if (next.x + .26f > surface.Left && next.x - .26f < surface.Right &&
                        position.y - .54f >= surface.Top - .02f && next.y - .54f <= surface.Top)
                        landing = Mathf.Max(landing, surface.Top);
                if (landing > float.NegativeInfinity)
                {
                    next.y = landing + .54f;
                    grounded = true;
                    velocity.y = 0;
                }
            }
            position = next;
            int previousSeason = season;
            season = Mathf.Clamp((int)(position.x / SeasonLength), 0, 3);
            if (grounded) checkpoint = Mathf.Max(checkpoint, Mathf.Floor(position.x / SectionLength) * SectionLength + 3);
            if (previousSeason != season) PlayTrack();
            CheckMainHazards();
            if (page == ScreenPage.Run) Interact();
        }

        void Interact()
        {
            foreach (Item item in items)
            {
                if (!item.Active) continue;
                float dx = Mathf.Abs(position.x - item.Art.position.x);
                float dy = Mathf.Abs(position.y - item.Art.position.y);
                if (dx > .77f || dy > 1.08f) continue;
                switch (item.Kind)
                {
                    case Kind.Coin:
                        if (dy > .69f) continue;
                        coins++;
                        collectedCoins++;
                        Consume(item, coinSound, 1f / 3f);
                        break;
                    case Kind.Gem:
                        RecordEmerald(item.Index);
                        Consume(item, gemSound);
                        break;
                    case Kind.Spring:
                        if (dy < .73f && velocity.y <= 0)
                        {
                            velocity.y = 17;
                            grounded = false;
                            grace = 0;
                            Effect(springSound);
                        }
                        break;
                    case Kind.Enemy:
                        if (dy > .77f) continue;
                        bool stomp = position.y >= item.Art.position.y + .34f && velocity.y < 0;
                        if (super || attackTime > 0 || stomp)
                        {
                            enemies++;
                            if (stomp) velocity.y = 10;
                            Consume(item, enemySound);
                        }
                        else if (invulnerable <= 0)
                        {
                            Respawn();
                            return;
                        }
                        break;
                    case Kind.Gate:
                        Finish();
                        return;
                }
            }
        }

        void Respawn()
        {
            falls++;
            if (falls >= HitsPerRun) { Lose("Sanic ran out of lives."); return; }
            position = new Vector2(checkpoint, .56f);
            velocity = Vector2.zero;
            super = boosting = false;
            invulnerable = 1.45f;
            elapsed += 5;
            season = Mathf.Clamp((int)(checkpoint / SeasonLength), 0, 3);
            PlayTrack();
            MoveCamera(true);
        }

        void Consume(Item item, AudioClip clip, float volume = 1f)
        {
            item.Active = false;
            item.Art.gameObject.SetActive(false);
            Effect(clip, volume);
        }

        void Finish()
        {
            timePoints = Mathf.RoundToInt((bonus ? 11000 : 45000) / (1 + elapsed / (bonus ? 57 : 92)));
            score = timePoints + collectedCoins * 10 + enemies * 75;
            vaultComplete = bonus;
            lastRunTitle = $"{(vaultComplete ? "Bonus cleared" : "Run complete")}   /   {score:N0} points";
            lastRunDetail = $"{Clock()}   /   {timePoints:N0} time points   /   {collectedCoins} coins   /   {enemies} drones";
            if (bonus) Build(false);
            ShowHome();
        }

        void LateUpdate()
        {
            if (page == ScreenPage.Menu || page == ScreenPage.Credits || page == ScreenPage.NewGame || page == ScreenPage.Exit)
            {
                PanHome(Time.unscaledDeltaTime);
                return;
            }
            if (page != ScreenPage.Run) return;
            foreach (Item item in items)
            {
                if (!item.Active || Mathf.Abs(item.Home.x - position.x) > 26) continue;
                if (item.Kind == Kind.Enemy)
                    item.Art.position = item.Home + new Vector2(Mathf.Sin(elapsed * 2 + item.Index) * 1.25f, 0);
                if (item.Kind == Kind.Gem || item.Kind == Kind.Coin)
                    item.Art.position = item.Home + new Vector2(0, Mathf.Sin(elapsed * 4 + item.Home.x) * .10f);
            }
            DrawRunner();
            MoveCamera(false);
        }

        void DrawRunner()
        {
            runner.position = position;
            body.localScale = new Vector3(facing, 1, 1);
            body.localRotation = Quaternion.Euler(0, 0, grounded ? -Mathf.Abs(velocity.x) * .65f : Mathf.Clamp(-velocity.y, -24, 24));
            body.localPosition = Vector2.up * (grounded ? Mathf.Sin(elapsed * 24) * Mathf.Abs(velocity.x) * .004f : 0);
            body.gameObject.SetActive(invulnerable <= 0 || Mathf.FloorToInt(invulnerable * 15) % 2 == 0);
            glow.gameObject.SetActive(super || boosting || attackTime > 0);
            sanic.enabled = !super && !bonus;
            superSanic.enabled = super || bonus;
            glow.localScale = Vector2.one * (1.65f + Mathf.Sin(elapsed * 25) * .26f);
        }

        void MoveCamera(bool immediate)
        {
            float halfWidth = view.orthographicSize * view.aspect;
            float lookAhead = bonus ? velocity.x * .24f : 3f + velocity.x * .10f;
            float x = Mathf.Clamp(position.x + lookAhead, halfWidth - 3, finishX + 5);
            float y = bonus ? 1.1f : Mathf.Clamp(3.4f + position.y * .36f, 2.8f, 7);
            PositionCamera(new Vector3(x, y, -10), Skies[season], immediate);
        }

        void PositionCamera(Vector3 desired, Color sky, bool immediate)
        {
            transform.position = immediate ? desired : Vector3.Lerp(transform.position, desired, 1 - Mathf.Exp(-9 * Time.deltaTime));
            view.backgroundColor = immediate ? sky : Color.Lerp(view.backgroundColor, sky, 3 * Time.deltaTime);
            for (int i = 0; i < scenery.Count; i++)
            {
                float center = i * SectionLength;
                scenery[i].localPosition = new Vector2(Mathf.Clamp((transform.position.x - center) * .12f, -5, 16), 0);
            }
        }

        void Panel(Rect rect, Color tint)
        {
            GUI.color = tint;
            GUI.DrawTexture(rect, white);
            GUI.color = Color.white;
        }

        static void Label(float x, float y, float w, float h, string value, int size, Color tint, bool bold = false)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal };
            style.normal.textColor = tint;
            GUI.Label(new Rect(x, y, w, h), value, style);
        }

        static bool Button(float x, float y, float w, string title)
        {
            var style = new GUIStyle(GUI.skin.button) { fontSize = 17, fontStyle = FontStyle.Bold };
            return GUI.Button(new Rect(x, y, w, 46), title, style);
        }

        static Color Hex(string hex, float alpha = 1)
        {
            int rgb = Convert.ToInt32(hex, 16);
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, alpha);
        }

    }
}
