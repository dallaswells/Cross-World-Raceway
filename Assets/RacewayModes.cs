using System.Collections.Generic;
using UnityEngine;

namespace SolsticeSprint
{
    public sealed partial class SprintGame
    {
        const string EmeraldKey = "CrossWorldRaceway.Emeralds";
        const int HitsPerRun = 3;
        const float VaultLength = 620;
        const float VaultFloor = -4.8f;
        const float VaultCeiling = 7f;
        const int TitleTrack = 5;
        static readonly string[] Tracks = { "Spring", "Summer", "Autumn", "Winter", "Bonus", "Title" };
        static readonly string[] CreditGroups = {
            "Game Design", "Character Art", "Map Design", "Obstacle Design", "Bonus Stage Design",
            "Player Movement and Flight", "Super Transformation", "Enemy and Attack Mechanics",
            "Coins, Emeralds, and Scoring", "Menus and Interface", "Sound Effects and Audio Integration"
        };

        enum ScreenPage { Menu, Run, Pause, GameOver, Credits, Exit, NewGame }
        ScreenPage page;
        readonly List<Rect> water = new List<Rect>();
        readonly List<Rect> hazards = new List<Rect>();
        AudioSource music;
        AudioClip springSound, enemySound, attackSound, superSound, gameOverSound, exitSound;
        AudioClip[] tracks = new AudioClip[Tracks.Length];
        SpriteRenderer sanic, superSanic;
        Sprite normalArt, flyingArt;
        Material superMaterial;
        int emeralds, collectedCoins;
        bool super, boosting, vaultComplete, exitPending, emeraldSavePending;
        double powerTime;
        float attackTime, exitAt, nextMusicCheck;
        string lossReason;
        string lastRunTitle, lastRunDetail;
        float homeTravel;

        void LoadMedia()
        {
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.loop = true;
            music.spatialBlend = 0;
            music.volume = .26f;
            CacheMusicTracks();

            coinSound = AudioAsset("Coin");
            gemSound = AudioAsset("Emerald");
            enemySound = AudioAsset("Enemy");
            springSound = AudioAsset("SpringPad");
            attackSound = AudioAsset("Attack");
            superSound = AudioAsset("Super");
            gameOverSound = AudioAsset("GameOver");
            exitSound = AudioAsset("Exit");
            emeralds = PlayerPrefs.GetInt(EmeraldKey, PlayerPrefs.GetInt(UnlockKey, 0) == 1 ? FullGemMask : 0)
                & FullGemMask;
            normalArt = LoadCharacterSprite("Sanic", 1.38f);
            flyingArt = LoadCharacterSprite("SuperSanic", 1.64f);
            Shader key = Resources.Load<Shader>("Raceway/SuperSprite");
            if (key) superMaterial = new Material(key);
        }

        static AudioClip AudioAsset(string name) => Resources.Load<AudioClip>("Raceway/Audio/" + name);

        void Effect(AudioClip clip, float volume = 1f)
        {
            if (clip) sound.PlayOneShot(clip, volume);
        }

        void CacheMusicTracks()
        {
            if (tracks == null || tracks.Length != Tracks.Length) System.Array.Resize(ref tracks, Tracks.Length);
            for (int i = 0; i < tracks.Length; i++)
            {
                if (!tracks[i]) tracks[i] = AudioAsset(Tracks[i]);
                if (tracks[i] && tracks[i].loadState == AudioDataLoadState.Unloaded)
                    tracks[i].LoadAudioData();
            }
        }

        bool HasBackgroundMusic => page == ScreenPage.Run || page == ScreenPage.Menu ||
            page == ScreenPage.Credits || page == ScreenPage.NewGame;

        void CheckMusic()
        {
            if (!music || !HasBackgroundMusic || Time.unscaledTime < nextMusicCheck) return;
            nextMusicCheck = Time.unscaledTime + .75f;
            PlayTrack();
        }

        void PlayTrack()
        {
            int trackIndex = page == ScreenPage.Run ? season : TitleTrack;
            if (tracks == null || tracks.Length != Tracks.Length || !tracks[trackIndex]) CacheMusicTracks();
            AudioClip target = tracks[trackIndex];
            music.volume = page == ScreenPage.Run ? .26f : .18f;
            if (!target || music.clip == target && music.isPlaying) return;
            music.clip = target;
            music.Play();
        }

        void RecordEmerald(int index)
        {
            int bit = 1 << index;
            if ((emeralds & bit) != 0) return;
            emeralds |= bit;
            PlayerPrefs.SetInt(EmeraldKey, emeralds);
            emeraldSavePending = true;
        }

        void SaveEmeralds()
        {
            if (!emeraldSavePending) return;
            PlayerPrefs.Save();
            emeraldSavePending = false;
        }

        void SetPage(ScreenPage next)
        {
            bool resuming = page == ScreenPage.Pause && next == ScreenPage.Run;
            page = next;
            if (next != ScreenPage.Run) SaveEmeralds();
            if (resuming) music.UnPause();
            switch (next)
            {
                case ScreenPage.Run:
                case ScreenPage.Menu:
                case ScreenPage.Credits:
                case ScreenPage.NewGame:
                    PlayTrack();
                    break;
                case ScreenPage.Pause:
                    music.Pause();
                    break;
                default:
                    music.Stop();
                    break;
            }
        }

        void StartCourse(bool vault)
        {
            SaveEmeralds();
            sound.Stop();
            music.Stop();
            Build(vault);
            SetPage(ScreenPage.Run);
        }

        void MainMenu()
        {
            sound.Stop();
            Build(false);
            ShowHome();
        }

        void ShowHome()
        {
            homeTravel = Mathf.Clamp(position.x - 3f, 0f, finishX - 25f);
            runner.gameObject.SetActive(false);
            SetPage(ScreenPage.Menu);
            PanHome(0);
        }

        void PanHome(float dt)
        {
            const float startingX = 16f;
            float length = Mathf.Max(1f, finishX - startingX - 12f);
            homeTravel = Mathf.Repeat(homeTravel + dt * 8.5f, length * 2);
            float x = startingX + Mathf.PingPong(homeTravel, length);
            float y = 3.7f + Mathf.Sin(x * .014f) * .8f;
            int visibleSeason = Mathf.Clamp((int)(x / SeasonLength), 0, Skies.Length - 2);
            Color sky = Skies[visibleSeason];
            if (visibleSeason < 3)
            {
                float boundary = (visibleSeason + 1) * SeasonLength;
                sky = Color.Lerp(sky, Skies[visibleSeason + 1], Mathf.InverseLerp(boundary - 23f, boundary, x));
            }
            PositionCamera(new Vector3(x, y, -10), sky, dt == 0);
        }

        void StartNewGame()
        {
            emeraldSavePending = false;
            emeralds = 0;
            PlayerPrefs.DeleteKey(EmeraldKey);
            PlayerPrefs.DeleteKey(UnlockKey);
            PlayerPrefs.Save();
            lastRunTitle = lastRunDetail = null;
            StartCourse(false);
        }

        static Sprite LoadCharacterSprite(string name, float size)
        {
            Texture2D texture = Resources.Load<Texture2D>("Raceway/Art/" + name);
            if (!texture) return null;
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(.5f, .47f), texture.height / size, 0, SpriteMeshType.FullRect);
        }

        SpriteRenderer Character(string name, Sprite sprite)
        {
            var art = new GameObject(name);
            art.transform.SetParent(body, false);
            var renderer = art.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 12;
            renderer.sprite = sprite;
            return renderer;
        }

        void OnDestroy()
        {
            SaveEmeralds();
            if (normalArt) Destroy(normalArt);
            if (flyingArt) Destroy(flyingArt);
            if (superMaterial) Destroy(superMaterial);
        }

        void AddWater(int section, float left, float right)
        {
            water.Add(Rect.MinMaxRect(left, -8, right, -.74f));
            float width = right - left;
            float center = (left + right) / 2;
            Color tint = Color.Lerp(Hex("188AC5"), Skies[section], .25f);
            Shape(world, "Deep water", new Vector2(center, -4.3f), new Vector2(width, 7.1f), tint, 2, 0);
            Shape(world, "Water surface", new Vector2(center, -.8f), new Vector2(width, .18f), Hex("8DEAFF"), 3, 0);
            for (float x = left + .4f; x < right - .3f; x += 1.15f)
                Shape(world, "Ripple", new Vector2(x, -1.25f - Mathf.Abs(Mathf.Sin(x))), new Vector2(.72f, .08f), Hex("55BAD9"), 3, 1);
        }

        void AddSpikes(int section, float x, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float center = x + i * .62f;
                hazards.Add(Rect.MinMaxRect(center - .20f, 0, center + .20f, .52f));
                Shape(world, "Spike", new Vector2(center, .32f), new Vector2(.66f, .64f), Hex("20324E"), 4, 3);
                Shape(world, "Spike tip", new Vector2(center, .41f), new Vector2(.32f, .35f), Rims[section], 5, 3);
            }
        }

        void CheckMainHazards()
        {
            foreach (Rect pool in water)
                if (pool.Contains(new Vector2(position.x, position.y - .42f)))
                {
                    Lose("Sanic drowned.");
                    return;
                }
            if (position.y < -8) { Respawn(); return; }
            if (invulnerable > 0) return;
            foreach (Rect spike in hazards)
                if (Overlaps(spike, .24f, .43f)) { Respawn(); return; }
        }

        bool Overlaps(Rect bounds, float halfWidth, float halfHeight)
        {
            return position.x + halfWidth > bounds.xMin && position.x - halfWidth < bounds.xMax
                && position.y + halfHeight > bounds.yMin && position.y - halfHeight < bounds.yMax;
        }

        void MakeTunnel()
        {
            const float left = -19;
            const float right = VaultLength + 23;
            float center = (left + right) / 2;
            float width = right - left;
            Shape(world, "Tunnel interior", new Vector2(center, 1), new Vector2(width, 13), Hex("202446"), -9, 0);
            TubeBlock(left, right, -12, VaultFloor);
            TubeBlock(left, right, VaultCeiling, 15);
            for (int x = -10; x < right; x += 8)
            {
                Shape(world, "Tunnel rib", new Vector2(x, 1), new Vector2(.18f, 11.8f), Hex("30365B"), -7, 0);
                Shape(world, "Ceiling light", new Vector2(x, VaultCeiling + .55f), new Vector2(2.35f, .12f), Rims[4], 2, 0);
                Shape(world, "Floor light", new Vector2(x, VaultFloor - .55f), new Vector2(2.35f, .12f), Rims[4], 2, 0);
            }
            for (int i = 0; i < 5; i++)
            {
                float x = 27 + i * 114;
                float direction = i % 2 == 0 ? 1 : -1;
                float centerY = 1.1f;
                float opening = 2.35f - i * .16f;

                // A first gate leads into a room with two ways around a wide baffle.
                TunnelGate(x, 4.2f + i * .6f, centerY + direction * 2.4f, opening);
                float baffleY = centerY + direction * (.30f + i * .16f);
                TubeBlock(x + 23, x + 36 + i, baffleY - 1.85f, baffleY + 1.85f);
                CoinTrail(x + 19, baffleY + 3.18f, 5, 4f);
                CoinTrail(x + 19, baffleY - 3.18f, 5, 4f);

                // Two offset openings make a chicane with room to slow down and line up.
                TunnelGate(x + 52, 4.5f, centerY - direction * (2.5f + .13f * i), opening);
                TunnelGate(x + 66 + i, 3.7f, centerY + direction * 1.65f, opening);
                float shelfStart = x + 84;
                if (direction > 0)
                {
                    TubeBlock(shelfStart, x + 101, VaultFloor, -.55f);
                    TubeBlock(shelfStart + 3, x + 98, VaultFloor, .62f + .18f * i);
                }
                else
                {
                    TubeBlock(shelfStart, x + 101, 2.75f, VaultCeiling);
                    TubeBlock(shelfStart + 3, x + 98, 1.58f - .18f * i, VaultCeiling);
                }
                CoinTrail(shelfStart, centerY + direction * 1.9f, 5, 3.8f);
            }
            CoinTrail(7, 1.15f, 5, 2.6f);
            TunnelGate(598, 5.8f, -.55f, 1.78f);
            CoinTrail(609, 1.2f, 3, 3f);
            AddItem(Kind.Gate, finishX, 1.2f);
        }

        void TubeBlock(float left, float right, float bottom, float top)
        {
            hazards.Add(Rect.MinMaxRect(left, bottom, right, top));
            float width = right - left;
            float height = top - bottom;
            var center = new Vector2((left + right) / 2, (top + bottom) / 2);
            Shape(world, "Pipe wall", center, new Vector2(width, height), Hex("343D68"), 0, 0);
            Shape(world, "Pipe rim", center + Vector2.up * (height * .5f - .1f), new Vector2(width, .2f), Hex("72C9C9"), 1, 0);
            Shape(world, "Pipe rim", center - Vector2.up * (height * .5f - .1f), new Vector2(width, .2f), Hex("426D8C"), 1, 0);
        }

        void TunnelGate(float x, float width, float openingY, float halfOpening)
        {
            TubeBlock(x, x + width, VaultFloor, openingY - halfOpening);
            TubeBlock(x, x + width, openingY + halfOpening, VaultCeiling);
            CoinTrail(x - 2f, openingY, 4, 2.65f);
        }

        void CoinTrail(float x, float y, int count, float spacing)
        {
            for (int i = 0; i < count; i++) AddItem(Kind.Coin, x + i * spacing, y);
        }

        void FlightVelocity(float dt, float horizontal, float vertical, float cruiseSpeed, float boostSpeed)
        {
            float horizontalSpeed = boosting ? boostSpeed : cruiseSpeed;
            velocity.x = Mathf.MoveTowards(velocity.x, horizontal * horizontalSpeed, 55f * dt);
            velocity.y = Mathf.MoveTowards(velocity.y, vertical * 8.8f, 39f * dt);
        }

        void Fly(float dt, float horizontal, float vertical)
        {
            FlightVelocity(dt, horizontal, vertical, 13.5f, 23f);
            position += velocity * dt;
            if (position.x < .65f)
            {
                position.x = .65f;
                velocity.x = 0;
            }
            foreach (Rect wall in hazards)
                if (Overlaps(wall, .32f, .46f)) { Lose("Sanic hit a pipe wall."); return; }
            if (position.x >= finishX) { Finish(); return; }
            Interact();
        }

        void Lose(string reason)
        {
            lossReason = reason;
            SetPage(ScreenPage.GameOver);
            Effect(gameOverSound);
        }

        void ToggleSuper()
        {
            if (bonus || emeralds != FullGemMask) return;
            if (super) { super = false; return; }
            if (coins <= 0) return;
            super = true;
            velocity.y = 0;
            Effect(superSound);
        }

        void UpdatePower(float dt, bool wantsBoost)
        {
            bool wasBoosting = boosting;
            boosting = wantsBoost && coins > 0;
            if (boosting || super)
            {
                // Flying as Super Sanic and boosting share the same coin drain.
                powerTime += dt;
                while (powerTime + 0.000001 >= 1 && coins > 0)
                {
                    powerTime = System.Math.Max(0, powerTime - 1);
                    coins--;
                }
            }
            if (coins == 0) super = boosting = false;
            if (boosting && !wasBoosting) Effect(superSound);
        }

        void ConfirmExit()
        {
            if (exitPending) return;
            exitPending = true;
            Effect(exitSound);
            exitAt = Time.realtimeSinceStartup + (exitSound ? exitSound.length : 0);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
