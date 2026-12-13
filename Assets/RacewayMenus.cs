using UnityEngine;

namespace SolsticeSprint
{
    public sealed partial class SprintGame
    {
        void OnGUI()
        {
            if (!world) return;
            float scale = Mathf.Min(Screen.width / 1000f, Screen.height / 560f);
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));

            if (page == ScreenPage.Run) { RaceHud(width); return; }
            if (page == ScreenPage.Menu) { Menu(width, height); return; }
            Panel(new Rect(0, 0, width, height), Hex("10152D", .66f));
            float x = (width - 540) / 2;
            float y = (height - 420) / 2;
            Panel(new Rect(x, y, 540, 420), Hex("202B46"));
            Panel(new Rect(x, y, 540, 5), Rims[season]);
            x += 30;
            y += 20;

            switch (page)
            {
                case ScreenPage.Pause:
                    Heading(x, y, "Paused");
                    if (Button(x, y + 100, 232, "Resume  [Esc]")) SetPage(ScreenPage.Run);
                    if (Button(x + 248, y + 100, 232, "Retry  [R]")) StartCourse(bonus);
                    if (Button(x, y + 158, 232, "Main menu")) MainMenu();
                    Label(x, y + 228, 480, 24, bonus ? "A / D move   •   W / S fly   •   Shift boosts" :
                        "A / D run   •   Space jumps   •   X attacks   •   Shift boosts", 16, Hex("C4D1E6"));
                    if (!bonus) Label(x, y + 256, 480, 24, "T transforms with 7 emeralds   •   W / S fly as Super Sanic", 16, Hex("C4D1E6"));
                    break;
                case ScreenPage.GameOver:
                    Heading(x, y, "Game over");
                    Label(x, y + 64, 480, 32, lossReason, 19, Hex("C4D1E6"));
                    if (Button(x, y + 128, 232, "Retry  [R]")) StartCourse(bonus);
                    if (Button(x + 248, y + 128, 232, "Main menu")) MainMenu();
                    break;
                case ScreenPage.Credits:
                    Heading(x, y, "Credits");
                    for (int i = 0; i < CreditGroups.Length; i++)
                        Label(x, y + 56 + i * 22, 480, 21, CreditGroups[i] + " by Dallas Wells", 15, Color.white);
                    Label(x, y + 302, 480, 25, "Music by Crush 40", 16, Rims[0], true);
                    if (Button(x, y + 338, 224, "Main menu")) SetPage(ScreenPage.Menu);
                    break;
                case ScreenPage.NewGame:
                    Heading(x, y, "Start a new game?");
                    Label(x, y + 66, 480, 32, "Clear all Chaos Emeralds and lock the bonus stage?", 16, Hex("C4D1E6"));
                    if (Button(x, y + 128, 232, "Clear and start")) StartNewGame();
                    if (Button(x + 248, y + 128, 232, "Cancel")) SetPage(ScreenPage.Menu);
                    break;
                case ScreenPage.Exit:
                    Heading(x, y, "Exit game?");
                    Label(x, y + 66, 480, 32, "Are you sure you want to exit?", 19, Hex("C4D1E6"));
                    GUI.enabled = !exitPending;
                    if (Button(x, y + 128, 232, "Yes, exit")) ConfirmExit();
                    if (Button(x + 248, y + 128, 232, "No, go back")) SetPage(ScreenPage.Menu);
                    GUI.enabled = true;
                    break;
            }
        }

        void Menu(float width, float height)
        {
            Panel(new Rect(0, 0, width, height), Hex("10152D", .30f));
            float center = width * .5f;
            float titleTop = height * .10f;
            var title = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 58,
                fontStyle = FontStyle.Bold
            };
            title.normal.textColor = Hex("10152D", .85f);
            GUI.Label(new Rect(0, titleTop + 4, width, 80), "Cross World Raceway", title);
            title.normal.textColor = Hex("FFF3D6");
            GUI.Label(new Rect(0, titleTop, width, 80), "Cross World Raceway", title);
            Panel(new Rect(center - 46, titleTop + 82, 92, 4), Hex("A4E6BB"));

            float x = center - 120;
            float y = height * .33f;
            if (Button(x, y, 240, "Play  [Enter]")) StartCourse(false);
            if (Button(x, y + 54, 240, "New Game")) SetPage(ScreenPage.NewGame);
            if (Button(x, y + 108, 240, "Exit Game")) SetPage(ScreenPage.Exit);
            GUI.enabled = emeralds == FullGemMask;
            if (Button(x, y + 162, 240, "Bonus Stage  [B]")) StartCourse(true);
            GUI.enabled = true;

            if (!string.IsNullOrEmpty(lastRunTitle))
            {
                float resultX = center - 224;
                float resultY = height - 114;
                Panel(new Rect(resultX, resultY, 448, 69), Hex("202B46", .91f));
                Label(resultX + 14, resultY + 5, 420, 30, lastRunTitle, 20, Hex("A4E6BB"), true);
                Label(resultX + 14, resultY + 35, 420, 25, lastRunDetail, 15, Color.white);
            }

            if (Button(20, height - 64, 142, "Credits")) SetPage(ScreenPage.Credits);
            float left = width - 275;
            float top = height - 73;
            Panel(new Rect(left, top, 255, 55), Hex("202B46", .93f));
            Label(left + 12, top + 4, 230, 21, "Chaos Emeralds", 15, Color.white, true);
            EmeraldSlots(left + 13, top + 32, emeralds);
        }

        void RaceHud(float width)
        {
            Panel(new Rect(20, 18, 322, 110), Hex("202B46", .95f));
            Label(35, 27, 290, 24, SeasonNames[season], 20, Rims[season], true);
            Label(35, 54, 290, 22, bonus ? $"{Clock()}     {coins} coins" :
                $"{Clock()}     {coins} coins     {HitsPerRun - falls} lives", 16, Color.white);
            if (bonus) Label(35, 80, 290, 22, "A / D travel   /   W / S steer", 15, Hex("A1FFE3"), true);
            else if (super) Label(35, 80, 290, 22, "Super Sanic   /   W climb   /   S dive", 15, Hex("A1FFE3"), true);
            else EmeraldSlots(36, 87, emeralds);
            Label(35, 100, 290, 22, boosting ? "Boost active   /   1 coin per second" :
                super ? "T to revert   /   1 coin per second" : "Hold Shift to boost   /   1 coin per second", 14, Hex("A1FFE3"));
            Panel(new Rect(width - 248, 28, 224, 7), Hex("293653", .8f));
            Panel(new Rect(width - 248, 28, 224 * Mathf.Clamp01(position.x / finishX), 7), Rims[season]);
        }

        void EmeraldSlots(float x, float y, int owned)
        {
            for (int i = 0; i < Gems.Length; i++)
                Panel(new Rect(x + i * 27, y, 20, 9), (owned & (1 << i)) != 0 ? Gems[i] : Hex("55627E"));
        }

        static void Heading(float x, float y, string text) => Label(x, y, 480, 55, text, 37, Color.white, true);

        string Clock()
        {
            int tenths = Mathf.FloorToInt(elapsed * 10);
            return $"{tenths / 600:00}:{tenths / 10 % 60:00}.{tenths % 10}";
        }
    }
}
