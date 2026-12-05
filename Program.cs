
// Tower Defence using SplashKit (C#)
// Controls: press 1 = Basic tower, 2 = Sniper tower, then LEFT-CLICK a grey square to build.
// Hover the mouse over a tower and press U to upgrade it (max level 3).
// Press R to restart after win / game over.

using System;
using System.Collections.Generic;
using System.IO;
using SplashKitSDK;

public enum TowerType { Basic, Sniper }
public enum GameState { Playing, Won, Lost }

// ---------------- ENEMIES (inheritance) ----------------

public class Enemy
{
    public double X, Y;
    public int Health, MaxHealth, Reward;
    public double Speed;
    public int Waypoint = 1;
    public int Radius = 10;
    public int LifeCost = 1;
    public Color BodyColor;

    public Enemy(double x, double y, int health, double speed, int reward, Color color)
    {
        X = x; Y = y;
        Health = health; MaxHealth = health;
        Speed = speed; Reward = reward; BodyColor = color;
    }

    public bool Move(int[] pathX, int[] pathY)
    {
        if (Waypoint >= pathX.Length) return true;

        double dx = pathX[Waypoint] - X;
        double dy = pathY[Waypoint] - Y;
        double dist = Math.Sqrt(dx * dx + dy * dy);

        if (dist <= Speed)
        {
            X = pathX[Waypoint];
            Y = pathY[Waypoint];
            Waypoint++;
        }
        else
        {
            X += dx / dist * Speed;
            Y += dy / dist * Speed;
        }

        return Waypoint >= pathX.Length;
    }

    protected void DrawHealthBar()
    {
        double width = 30.0 * Math.Max(0, Health) / MaxHealth;
        SplashKit.FillRectangle(Color.Red, X - 15, Y - Radius - 10, 30, 4);
        SplashKit.FillRectangle(Color.Green, X - 15, Y - Radius - 10, width, 4);
    }

    public virtual void Draw()
    {
        SplashKit.FillCircle(BodyColor, X, Y, Radius);
        DrawHealthBar();
    }
}

public class NormalEnemy : Enemy
{
    public NormalEnemy(double x, double y)
        : base(x, y, 10, 1.5, 5, Color.Green) { }
}

public class FastEnemy : Enemy
{
    public FastEnemy(double x, double y)
        : base(x, y, 6, 2.5, 7, Color.Yellow)
    {
        Radius = 7;
    }
}

public class TankEnemy : Enemy
{
    public TankEnemy(double x, double y)
        : base(x, y, 40, 0.8, 15, Color.Black)
    {
        Radius = 14;
        LifeCost = 3;
    }

    public override void Draw()
    {
        SplashKit.FillRectangle(BodyColor, X - Radius, Y - Radius, Radius * 2, Radius * 2);
        DrawHealthBar();
    }
}

// ---------------- TOWER ----------------

public class Tower
{
    public const int MaxLevel = 3;

    public double X, Y, Range;
    public int Damage, Cooldown, Timer, Flash;
    public int Level = 1;
    public TowerType Type;

    private double targetX, targetY;

    public Tower(TowerType type, double x, double y)
    {
        Type = type;
        X = x;
        Y = y;

        switch (type)
        {
            case TowerType.Basic:
                Damage = 2;
                Range = 120;
                Cooldown = 30;
                break;

            case TowerType.Sniper:
                Damage = 6;
                Range = 200;
                Cooldown = 90;
                break;
        }
    }

    public static int CostOf(TowerType type)
    {
        if (type == TowerType.Basic) return 20;
        return 40;
    }

    public bool CanUpgrade()
    {
        return Level < MaxLevel;
    }

    public int UpgradeCost()
    {
        return CostOf(Type) / 2 * Level;
    }

    public void Upgrade()
    {
        Level++;
        Damage += (Type == TowerType.Basic) ? 1 : 3;
        Range += 15;
    }

    // LinkedList is used instead of List for active enemies.
    public void Update(LinkedList<Enemy> enemies)
    {
        if (Timer > 0) Timer--;
        if (Flash > 0) Flash--;
        if (Timer > 0) return;

        foreach (Enemy e in enemies)
        {
            double dx = e.X - X;
            double dy = e.Y - Y;
            double dist = Math.Sqrt(dx * dx + dy * dy);

            if (e.Health > 0 && dist <= Range)
            {
                e.Health -= Damage;
                targetX = e.X;
                targetY = e.Y;
                Flash = 6;
                Timer = Cooldown;
                return;
            }
        }
    }

    public void Draw()
    {
        Color c = (Type == TowerType.Basic) ? Color.Blue : Color.Purple;

        SplashKit.FillCircle(c, X, Y, 12 + Level * 2);
        SplashKit.DrawText(Level.ToString(), Color.White, X - 3, Y - 5);

        if (Flash > 0)
            SplashKit.DrawLine(Color.Yellow, X, Y, targetX, targetY);
    }
}

// ---------------- GAME ----------------

public class Game
{
    private const int TotalWaves = 5;
    private const string SaveFile = "scores.txt";

    // Original path coordinates
    private int[] pathX = { 0, 200, 200, 550, 550, 800 };
    private int[] pathY = { 300, 300, 100, 100, 450, 450 };

    // Original tower slot coordinates
    private int[] slotX = { 100, 100, 300, 400, 450, 650, 650, 350 };
    private int[] slotY = { 230, 370, 200, 250, 350, 300, 200, 450 };

    // LinkedList stores currently active enemies.
    private LinkedList<Enemy> enemies = new LinkedList<Enemy>();

    private List<Tower> towers = new List<Tower>();
    private List<int> topScores = new List<int>();

    private int coins, lives, wave, score, spawned, spawnTimer;
    private TowerType selected;
    private GameState state;

    public Game()
    {
        LoadScores();
        Reset();
    }

    private void Reset()
    {
        enemies.Clear();
        towers.Clear();

        coins = 50;
        lives = 10;
        wave = 1;
        score = 0;
        spawned = 0;
        spawnTimer = 60;

        selected = TowerType.Basic;
        state = GameState.Playing;
    }

    private int EnemiesInWave()
    {
        return 5 + wave * 4;
    }

    // ---------------- LEADERBOARD ----------------

    private void LoadScores()
    {
        topScores.Clear();

        if (!File.Exists(SaveFile)) return;

        foreach (string line in File.ReadAllLines(SaveFile))
        {
            int value;

            if (int.TryParse(line, out value))
                topScores.Add(value);
        }

        topScores.Sort();
        topScores.Reverse();
    }

    private void SaveScore()
    {
        if (score <= 0) return;

        topScores.Add(score);
        topScores.Sort();
        topScores.Reverse();

        while (topScores.Count > 5)
            topScores.RemoveAt(topScores.Count - 1);

        List<string> lines = new List<string>();

        foreach (int s in topScores)
            lines.Add(s.ToString());

        File.WriteAllLines(SaveFile, lines);
    }

    private int BestScore()
    {
        if (topScores.Count > 0) return topScores[0];
        return 0;
    }

    // ---------------- UPDATE ----------------

    public void Update()
    {
        if (state != GameState.Playing)
        {
            foreach (Tower t in towers)
                t.Flash = 0;

            if (SplashKit.KeyTyped(KeyCode.RKey))
                Reset();

            return;
        }

        HandleInput();
        SpawnEnemies();

        foreach (Tower t in towers)
            t.Update(enemies);

        MoveEnemies();
        CheckWaveEnd();
    }

    private bool SlotTaken(int i)
    {
        foreach (Tower t in towers)
        {
            if (t.X == slotX[i] && t.Y == slotY[i])
                return true;
        }

        return false;
    }

    // ---------------- INPUT ----------------

    private void HandleInput()
    {
        if (SplashKit.KeyTyped(KeyCode.Num1Key))
            selected = TowerType.Basic;

        if (SplashKit.KeyTyped(KeyCode.Num2Key))
            selected = TowerType.Sniper;

        if (SplashKit.MouseClicked(MouseButton.LeftButton))
        {
            double mx = SplashKit.MouseX();
            double my = SplashKit.MouseY();

            for (int i = 0; i < slotX.Length; i++)
            {
                bool clicked =
                    Math.Abs(mx - slotX[i]) <= 20 &&
                    Math.Abs(my - slotY[i]) <= 20;

                if (clicked && !SlotTaken(i) &&
                    coins >= Tower.CostOf(selected))
                {
                    towers.Add(new Tower(selected, slotX[i], slotY[i]));
                    coins -= Tower.CostOf(selected);
                }
            }
        }

        // Upgrade the tower under the mouse.
        if (SplashKit.KeyTyped(KeyCode.UKey))
        {
            double mx = SplashKit.MouseX();
            double my = SplashKit.MouseY();

            foreach (Tower t in towers)
            {
                bool hover =
                    Math.Abs(mx - t.X) <= 20 &&
                    Math.Abs(my - t.Y) <= 20;

                if (hover && t.CanUpgrade() && coins >= t.UpgradeCost())
                {
                    coins -= t.UpgradeCost();
                    t.Upgrade();
                    break;
                }
            }
        }
    }

    // ---------------- CREATE ENEMY ----------------

    private Enemy CreateEnemy(int number)
    {
        Enemy e;

        if (number % 5 == 4)
            e = new TankEnemy(pathX[0], pathY[0]);
        else if (number % 3 == 2)
            e = new FastEnemy(pathX[0], pathY[0]);
        else
            e = new NormalEnemy(pathX[0], pathY[0]);

        e.Health += (wave - 1) * 7;
        e.MaxHealth = e.Health;
        e.Speed += (wave - 1) * 0.1;

        return e;
    }

    // ---------------- SPAWN ENEMIES ----------------

    private void SpawnEnemies()
    {
        if (spawned >= EnemiesInWave()) return;

        spawnTimer--;

        if (spawnTimer <= 0)
        {
            // Add a new enemy node at the end of the LinkedList.
            enemies.AddLast(CreateEnemy(spawned));

            spawned++;
            spawnTimer = 40;
        }
    }

    // ---------------- MOVE AND REMOVE ENEMIES ----------------

    private void MoveEnemies()
    {
        // Start at the last node of the LinkedList.
        LinkedListNode<Enemy>? current = enemies.Last;

        while (current != null)
        {
            // Store the previous node before removing the current node.
            LinkedListNode<Enemy>? previous = current.Previous;

            Enemy e = current.Value;

            if (e.Health <= 0)
            {
                coins += e.Reward;
                score += e.Reward * 10;

                // Remove the current enemy node.
                enemies.Remove(current);
            }
            else if (e.Move(pathX, pathY))
            {
                lives = Math.Max(0, lives - e.LifeCost);

                // Remove the current enemy node.
                enemies.Remove(current);
            }

            current = previous;
        }

        if (lives <= 0)
        {
            state = GameState.Lost;
            SaveScore();
        }
    }

    // ---------------- CHECK WAVE ----------------

    private void CheckWaveEnd()
    {
        if (state != GameState.Playing) return;

        if (spawned >= EnemiesInWave() && enemies.Count == 0)
        {
            if (wave >= TotalWaves)
            {
                state = GameState.Won;
                SaveScore();
            }
            else
            {
                wave++;
                spawned = 0;
                spawnTimer = 120;
                coins += 10;
                score += 50;
            }
        }
    }

    // ---------------- DRAWING ----------------

    public void Draw()
    {
        // Original green background.
        SplashKit.ClearScreen(SplashKit.RGBColor(170, 215, 150));

        // Original brown path.
        Color pathColor = SplashKit.RGBColor(222, 184, 135);

        for (int i = 0; i < pathX.Length - 1; i++)
        {
            double left = Math.Min(pathX[i], pathX[i + 1]) - 20;
            double top = Math.Min(pathY[i], pathY[i + 1]) - 20;
            double w = Math.Abs(pathX[i + 1] - pathX[i]) + 40;
            double h = Math.Abs(pathY[i + 1] - pathY[i]) + 40;

            SplashKit.FillRectangle(pathColor, left, top, w, h);
        }

        // Original grey tower slots.
        for (int i = 0; i < slotX.Length; i++)
        {
            if (!SlotTaken(i))
            {
                SplashKit.FillRectangle(
                    Color.Gray,
                    slotX[i] - 20,
                    slotY[i] - 20,
                    40,
                    40);
            }
        }

        foreach (Tower t in towers)
            t.Draw();

        foreach (Enemy e in enemies)
            e.Draw();

        // Original information display.
        SplashKit.DrawText(
            "Coins: " + coins +
            "   Lives: " + lives +
            "   Wave: " + wave + "/" + TotalWaves +
            "   Score: " + score +
            "   High score: " + BestScore(),
            Color.Black, 10, 10);

        SplashKit.DrawText(
            "Selected: " + selected +
            " (cost " + Tower.CostOf(selected) +
            ")   [1] Basic 20   [2] Sniper 40   [U] upgrade tower under mouse",
            Color.Black, 10, 30);

        // Show upgrade cost when the mouse is over a tower.
        double mx = SplashKit.MouseX();
        double my = SplashKit.MouseY();

        foreach (Tower t in towers)
        {
            if (Math.Abs(mx - t.X) <= 20 &&
                Math.Abs(my - t.Y) <= 20)
            {
                string info = t.CanUpgrade()
                    ? "Upgrade cost: " + t.UpgradeCost()
                    : "MAX LEVEL";

                SplashKit.DrawText(info, Color.Black, t.X - 40, t.Y + 25);
            }
        }

        if (state == GameState.Won)
            SplashKit.DrawText("YOU WIN!  Press R to play again", Color.Black, 300, 280);

        if (state == GameState.Lost)
            SplashKit.DrawText("GAME OVER  Press R to play again", Color.Red, 300, 280);

        if (state != GameState.Playing)
        {
            SplashKit.DrawText("TOP 5 SCORES", Color.Black, 300, 310);

            for (int i = 0; i < topScores.Count; i++)
            {
                SplashKit.DrawText(
                    (i + 1) + ".  " + topScores[i],
                    Color.Black,
                    300,
                    330 + i * 20);
            }
        }
    }
}

// ---------------- MAIN ----------------

public class Program
{
    public static void Main()
    {
        Window gameWindow = new Window("Tower Defence", 800, 600);
        Game game = new Game();

        while (!gameWindow.CloseRequested)
        {
            SplashKit.ProcessEvents();
            game.Update();
            game.Draw();
            SplashKit.RefreshScreen(60);
        }
    }
}
