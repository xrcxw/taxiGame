using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace taxiGame
{
    public partial class Form1 : Form
    {
        private const int FrameIntervalMs = 16;

        private static readonly Size DefaultSize = new Size(800, 600);

        private const int HumanMinCount = 2;

        private const int HumanMaxCountExclusive = 6;

        private const float SpawnMargin = 25f;

        private const string BackgroundFileName = "road.png";

        private const string CarImageFileName = "car1.png";

        private const string HumanImageFileName = "human.png";

        private bool isFullScreen;

        private bool isPaused;

        private bool isGameOver;

        private bool showWalls;

        private FormWindowState previousWindowState;

        private FormBorderStyle previousBorderStyle;

        private readonly Size originalFormSize;

        private readonly Random random = new Random();

        private readonly string assetsPath;

        private Timer timer;

        private Car playerCar;

        private List<Wall> walls;

        private List<Human> humans;

        private int score;

        public Form1()
        {
            InitializeComponent();

            originalFormSize = DefaultSize;
            ClientSize = originalFormSize;

            assetsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets");

            DoubleBuffered = true;
            KeyPreview = true;

            BackgroundImage = Image.FromFile(Path.Combine(assetsPath, BackgroundFileName));
            BackgroundImageLayout = ImageLayout.Stretch;

            KeyDown += Form1_KeyDown;
            KeyUp += Form1_KeyUp;

            InitializeTimer();
            InitializeGame();
        }

        private void InitializeTimer()
        {
            timer = new Timer
            {
                Interval = FrameIntervalMs,
                Enabled = true
            };
            timer.Tick += TimerDoTick;
        }

        private void InitializeGame()
        {
            playerCar = new Car(310, 400, Path.Combine(assetsPath, CarImageFileName));

            InitializeWalls();
            InitializeHumans();
            score = 0;
            isPaused = false;
            isGameOver = false;
        }

        private void InitializeWalls()
        {
            walls = new List<Wall>
            {
                new Wall(0, 0, originalFormSize.Width, 1f),
                new Wall(0, originalFormSize.Height - 1f, originalFormSize.Width, 1f),
                new Wall(0, 0, 1f, originalFormSize.Height),
                new Wall(originalFormSize.Width - 1f, 0, 1f, originalFormSize.Height),
                new Wall(350, 285, 163, 400),
                new Wall(115, 285, 98, 225),
                new Wall(0, 0, 213, 115),
                new Wall(350, 0, 163, 115),
                new Wall(728, 0, 70, 600),
            };
        }

        private void InitializeHumans()
        {
            if (humans == null) humans = new List<Human>();
            else humans.Clear();
            var humanCount = random.Next(HumanMinCount, HumanMaxCountExclusive);
            var safety = 0;
            while (humans.Count < humanCount && safety < 200)
            {
                CreateHumanNearWall();
                safety++;
            }
        }

        private void CreateHumanNearWall()
        {
            var internalWalls = GetInternalWalls();
            if (internalWalls.Count == 0) return;
            var startWall = internalWalls[random.Next(internalWalls.Count)];
            var humanX = 0f;
            var humanY = 0f;
            var spawnTry = 0;
            do
            {
                GeneratePointVeryCloseToWall(startWall, out humanX, out humanY);
                spawnTry++;
            } while (!IsValidPoint(humanX, humanY) && spawnTry < 30);
            if (!IsValidPoint(humanX, humanY)) return;
            if (!TryPickDestinationPoint(internalWalls, startWall, humanX, humanY, out var destX, out var destY))
                return;
            var human = new Human(humanX, humanY, destX, destY, Path.Combine(assetsPath, HumanImageFileName))
            {
                Path = Pathfinding.FindPathBfsManhattan(
                    originalFormSize,
                    walls,
                    new PointF(humanX, humanY),
                    new PointF(destX, destY))
            };
            if (human.Path != null && human.Path.Count >= 2)
                humans.Add(human);
        }

        private List<Wall> GetInternalWalls()
        {
            var internalWalls = new List<Wall>();
            foreach (var wall in walls)
            {
                if (wall.OriginalWidth > 50 && wall.OriginalHeight > 50)
                    internalWalls.Add(wall);
            }
            return internalWalls;
        }

        private bool TryPickDestinationPoint(
            List<Wall> internalWalls,
            Wall startWall,
            float humanX, float humanY,
            out float destX, out float destY)
        {
            destX = 0;
            destY = 0;
            if (internalWalls.Count > 1)
            {
                var attempts = 0;
                while (attempts < 30)
                {
                    var destWall = internalWalls[random.Next(internalWalls.Count)];
                    if (destWall == startWall)
                    {
                        attempts++;
                        continue;
                    }
                    GeneratePointVeryCloseToWall(destWall, out destX, out destY);

                    if (IsValidPoint(destX, destY) && IsFarEnough(humanX, humanY, destX, destY, minDistance: 100))
                        return true;
                    attempts++;
                }
            }
            GeneratePointVeryCloseToWall(startWall, out destX, out destY);
            var tries = 0;
            while ((Math.Abs(destX - humanX) < 150 && Math.Abs(destY - humanY) < 150) && tries < 20)
            {
                GeneratePointVeryCloseToWall(startWall, out destX, out destY);
                tries++;
            }
            return IsValidPoint(humanX, humanY) && IsValidPoint(destX, destY);
        }

        private bool IsValidPoint(float x, float y)
        {
            if (x <= SpawnMargin || x >= originalFormSize.Width - SpawnMargin) return false;
            if (y <= SpawnMargin || y >= originalFormSize.Height - SpawnMargin) return false;
            return !IsPointInAnyWall(x, y);
        }

        private static bool IsFarEnough(float x1, float y1, float x2, float y2, float minDistance)
        {
            var dx = x2 - x1;
            var dy = y2 - y1;
            var dist = (float)Math.Sqrt(dx * dx + dy * dy);
            return dist > minDistance;
        }

        private void GeneratePointVeryCloseToWall(Wall wall, out float x, out float y)
        {
            var side = random.Next(4);
            var distance = 5 + random.Next(10);
            switch (side)
            {
                case 0:
                    x = wall.OriginalX + random.Next((int)wall.OriginalWidth);
                    y = wall.OriginalY - distance;
                    break;
                case 1:
                    x = wall.OriginalX + random.Next((int)wall.OriginalWidth);
                    y = wall.OriginalY + wall.OriginalHeight + distance;
                    break;
                case 2:
                    x = wall.OriginalX - distance;
                    y = wall.OriginalY + random.Next((int)wall.OriginalHeight);
                    break;
                default:
                    x = wall.OriginalX + wall.OriginalWidth + distance;
                    y = wall.OriginalY + random.Next((int)wall.OriginalHeight);
                    break;
            }
        }

        private bool IsPointInAnyWall(float x, float y)
        {
            foreach (var wall in walls)
            {
                if (x >= wall.OriginalX - 1 && x <= wall.OriginalX + wall.OriginalWidth + 1 &&
                    y >= wall.OriginalY - 1 && y <= wall.OriginalY + wall.OriginalHeight + 1)
                {
                    return true;
                }
            }
            return false;
        }

        private void TimerDoTick(object sender, EventArgs e)
        {
            UpdateGame();
            Invalidate();
        }

        private void UpdateGame()
        {
            if (isPaused || isGameOver) return;

            playerCar.Update(ClientSize, originalFormSize, walls);
            CheckHumanInteraction();

            if (playerCar.HasCollided)
                EndGame();
        }

        private void CheckHumanInteraction()
        {
            var carBounds = playerCar.GetOriginalBounds();
            for (var i = humans.Count - 1; i >= 0; i--)
            {
                var human = humans[i];
                if (human.State == Human.HumanState.Waiting &&
                    carBounds.IntersectsWith(human.GetBounds()))
                {
                    human.State = Human.HumanState.InTaxi;
                }
                if (human.State == Human.HumanState.InTaxi &&
                    IsCarNearDestination(playerCar, human.DestinationX, human.DestinationY))
                {
                    human.State = Human.HumanState.Delivered;
                    score += 100;
                    humans.RemoveAt(i);
                    if (humans.Count == 0)
                        InitializeHumans();
                }
            }
        }

        private static bool IsCarNearDestination(Car car, float destX, float destY)
        {
            var dx = car.OriginalX - destX;
            var dy = car.OriginalY - destY;
            var distance = (float)Math.Sqrt(dx * dx + dy * dy);
            return distance < 60;
        }

        private void EndGame()
        {
            isGameOver = true;
            timer.Enabled = false;
        }

        private void RestartGame()
        {
            isGameOver = false;
            isPaused = false;
            InitializeGame();
            timer.Enabled = true;
        }

        private void Form1_KeyDown(object sender, KeyEventArgs e)
        {
            if (isGameOver)
            {
                if (e.KeyCode == Keys.R)
                {
                    RestartGame();
                    e.Handled = true;
                }
                return;
            }
            switch (e.KeyCode)
            {
                case Keys.Escape:
                    Close();
                    break;
                case Keys.F4:
                    ToggleFullScreen();
                    e.Handled = true;
                    break;
                case Keys.P:
                    TogglePause();
                    e.Handled = true;
                    break;
                case Keys.W:
                    showWalls = !showWalls;
                    Invalidate();
                    break;
                case Keys.Left:
                    playerCar.TurnLeft();
                    break;
                case Keys.Right:
                    playerCar.TurnRight();
                    break;
                case Keys.Up:
                    playerCar.CurrentAcceleration = playerCar.Acceleration;
                    break;
                case Keys.Down:
                    playerCar.CurrentAcceleration = -playerCar.Acceleration;
                    break;
            }
        }

        private void Form1_KeyUp(object sender, KeyEventArgs e)
        {
            if (isGameOver) return;
            switch (e.KeyCode)
            {
                case Keys.Left:
                case Keys.Right:
                    playerCar.CurrentTurn = 0;
                    break;
                case Keys.Up:
                case Keys.Down:
                    playerCar.CurrentAcceleration = 0;
                    break;
            }
        }

        private void ToggleFullScreen()
        {
            if (isGameOver) return;
            if (!isFullScreen)
            {
                previousWindowState = WindowState;
                previousBorderStyle = FormBorderStyle;
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Maximized;
                isFullScreen = true;
            }
            else
            {
                FormBorderStyle = previousBorderStyle;
                WindowState = previousWindowState;
                ClientSize = originalFormSize;
                isFullScreen = false;
            }
            Invalidate();
        }

        private void TogglePause()
        {
            if (isGameOver) return;
            isPaused = !isPaused;
            timer.Enabled = !isPaused;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            foreach (var human in humans)
                human.Draw(e.Graphics, ClientSize, originalFormSize);
            if (showWalls)
            {
                foreach (var wall in walls)
                    wall.Draw(e.Graphics, ClientSize, originalFormSize);
            }
            DrawHud(e.Graphics);
            if (!isPaused && !isGameOver)
                playerCar.Draw(e.Graphics, ClientSize, originalFormSize);
            if (isPaused)
                DrawOverlayCentered(e.Graphics, "PAUSED");
            if (isGameOver)
                DrawGameOver(e.Graphics);
        }

        private void DrawHud(Graphics g)
        {
            using (var font = new Font("Arial", 16, FontStyle.Bold))
            {
                g.DrawString($"Очки: {score}", font, Brushes.White, 10, 10);
                var waitingHumans = 0;
                foreach (var human in humans)
                {
                    if (human.State == Human.HumanState.Waiting)
                        waitingHumans++;
                }
                g.DrawString($"Осталось: {waitingHumans}", font, Brushes.White, 10, 40);
            }
        }

        private void DrawOverlayCentered(Graphics g, string text)
        {
            using (var overlayBrush = new SolidBrush(Color.FromArgb(128, 0, 0, 0)))
            {
                g.FillRectangle(overlayBrush, ClientRectangle);
            }
            using (var font = new Font("Arial", 32, FontStyle.Bold))
            using (var brush = new SolidBrush(Color.White))
            {
                var size = g.MeasureString(text, font);
                var x = (Width - size.Width) / 2f;
                var y = (Height - size.Height) / 2f;
                g.DrawString(text, font, brush, x, y);
            }
        }

        private void DrawGameOver(Graphics g)
        {
            using (var overlayBrush = new SolidBrush(Color.FromArgb(128, 0, 0, 0)))
            {
                g.FillRectangle(overlayBrush, ClientRectangle);
            }
            using (var font = new Font("Arial", 32, FontStyle.Bold))
            using (var brush = new SolidBrush(Color.White))
            {
                var text = "GAME OVER";
                var size = g.MeasureString(text, font);
                var x = (Width - size.Width) / 2f;
                var y = (Height - size.Height) / 2f - 40f;
                g.DrawString(text, font, brush, x, y);
                var scoreText = $"Ваш счет: {score}";
                var scoreSize = g.MeasureString(scoreText, font);
                var scoreX = (Width - scoreSize.Width) / 2f;
                var scoreY = y + size.Height + 20f;
                g.DrawString(scoreText, font, brush, scoreX, scoreY);
                using (var smallFont = new Font("Arial", 16, FontStyle.Regular))
                {
                    var restartText = "Нажмите R для перезапуска";
                    var restartSize = g.MeasureString(restartText, smallFont);
                    var restartX = (Width - restartSize.Width) / 2f;
                    var restartY = scoreY + scoreSize.Height + 20f;
                    g.DrawString(restartText, smallFont, brush, restartX, restartY);
                }
            }
        }
    }

    public class Wall
    {
        public float OriginalX { get; set; }
        public float OriginalY { get; set; }
        public float OriginalWidth { get; set; }
        public float OriginalHeight { get; set; }

        public Wall(float x, float y, float width, float height)
        {
            OriginalX = x;
            OriginalY = y;
            OriginalWidth = width;
            OriginalHeight = height;
        }

        public RectangleF GetScaledBounds(Size currentSize, Size originalSize)
        {
            var scaleX = (float)currentSize.Width / originalSize.Width;
            var scaleY = (float)currentSize.Height / originalSize.Height;
            return new RectangleF(
                OriginalX * scaleX,
                OriginalY * scaleY,
                OriginalWidth * scaleX,
                OriginalHeight * scaleY);
        }

        public void Draw(Graphics g, Size currentSize, Size originalSize)
        {
            var bounds = GetScaledBounds(currentSize, originalSize);
            using (var fill = new SolidBrush(Color.FromArgb(100, Color.Red)))
            {
                g.FillRectangle(fill, bounds);
            }
            g.DrawRectangle(Pens.DarkRed, bounds.X, bounds.Y, bounds.Width, bounds.Height);
        }
    }

    public class Car
    {
        public float OriginalX { get; set; }
        public float OriginalY { get; set; }
        public float Speed { get; set; }
        public float Direction { get; set; }
        public float MaxSpeed { get; set; }
        public float Acceleration { get; set; }
        public float TurnSpeed { get; set; }
        public bool HasCollided { get; private set; }

        private const float OriginalCarWidth = 60f;

        private const float OriginalCarHeight = 40f;

        private float scaleX = 1f;

        private float scaleY = 1f;

        public Image CarImage { get; set; }
        public float CurrentTurn { get; set; }
        public float CurrentAcceleration { get; set; }

        public Car(float originalX, float originalY, string imagePath)
        {
            OriginalX = originalX;
            OriginalY = originalY;
            Speed = 0;
            Direction = 0;
            MaxSpeed = 8f;
            Acceleration = 0.3f;
            TurnSpeed = 3f;
            CarImage = Image.FromFile(imagePath);
        }

        public void Update(Size currentSize, Size originalSize, List<Wall> walls)
        {
            if (HasCollided) return;
            var previousX = OriginalX;
            var previousY = OriginalY;
            scaleX = (float)currentSize.Width / originalSize.Width;
            scaleY = (float)currentSize.Height / originalSize.Height;
            Direction += CurrentTurn;
            Speed += CurrentAcceleration;
            if (Speed > MaxSpeed) Speed = MaxSpeed;
            if (Speed < -MaxSpeed * 0.5f) Speed = -MaxSpeed * 0.5f;
            if (Math.Abs(Speed) < 0.3f) Speed = 0;
            var rad = Direction * (float)Math.PI / 180f;
            OriginalX += (float)Math.Sin(rad) * Speed / scaleX;
            OriginalY -= (float)Math.Cos(rad) * Speed / scaleY;
            var carBoundsOriginal = GetOriginalBounds();
            foreach (var wall in walls)
            {
                var wallBounds = new RectangleF(
                    wall.OriginalX,
                    wall.OriginalY,
                    wall.OriginalWidth,
                    wall.OriginalHeight);
                if (carBoundsOriginal.IntersectsWith(wallBounds))
                {
                    HasCollided = true;
                    OriginalX = previousX;
                    OriginalY = previousY;
                    Speed = 0;
                    return;
                }
            }
        }

        public RectangleF GetOriginalBounds()
        {
            var width = OriginalCarWidth / scaleX;
            var height = OriginalCarHeight / scaleY;
            var shrinkFactor = 0.8f;
            var shrunkWidth = width * shrinkFactor;
            var shrunkHeight = height * shrinkFactor;
            return new RectangleF(
                OriginalX - shrunkWidth / 2f,
                OriginalY - shrunkHeight / 2f,
                shrunkWidth,
                shrunkHeight);
        }

        public void TurnLeft()
        {
            if (!HasCollided) CurrentTurn = -TurnSpeed;
        }

        public void TurnRight()
        {
            if (!HasCollided) CurrentTurn = TurnSpeed;
        }

        public void Draw(Graphics g, Size currentSize, Size originalSize)
        {
            var currentX = OriginalX * scaleX;
            var currentY = OriginalY * scaleY;
            g.TranslateTransform(currentX, currentY);
            g.RotateTransform(Direction);
            var width = OriginalCarWidth * scaleX;
            var height = OriginalCarHeight * scaleY;
            g.DrawImage(CarImage, -width / 2f, -height / 2f, width, height);
            g.ResetTransform();
        }
    }

    public class Human
    {
        public float OriginalX { get; set; }
        public float OriginalY { get; set; }
        public float DestinationX { get; set; }
        public float DestinationY { get; set; }
        public Image HumanImage { get; set; }

        public List<PointF> Path { get; set; } = new List<PointF>();

        public enum HumanState { Waiting, InTaxi, Delivered }
        public HumanState State { get; set; }

        private const float OriginalHumanWidth = 20f;

        private const float OriginalHumanHeight = 40f;

        public Human(float x, float y, float destX, float destY, string imagePath)
        {
            OriginalX = x;
            OriginalY = y;
            DestinationX = destX;
            DestinationY = destY;
            State = HumanState.Waiting;
            HumanImage = Image.FromFile(imagePath);
        }

        public RectangleF GetBounds()
        {
            var shrinkFactor = 0.9f;
            return new RectangleF(
                OriginalX - (OriginalHumanWidth * shrinkFactor) / 2f,
                OriginalY - (OriginalHumanHeight * shrinkFactor) / 2f,
                OriginalHumanWidth * shrinkFactor,
                OriginalHumanHeight * shrinkFactor);
        }

        public void Draw(Graphics g, Size currentSize, Size originalSize)
        {
            if (State == HumanState.Delivered) return;
            var scaleX = (float)currentSize.Width / originalSize.Width;
            var scaleY = (float)currentSize.Height / originalSize.Height;
            if (State == HumanState.Waiting)
            {
                var x = OriginalX * scaleX;
                var y = OriginalY * scaleY;
                var width = OriginalHumanWidth * scaleX;
                var height = OriginalHumanHeight * scaleY;

                g.DrawImage(HumanImage, x - width / 2f, y - height / 2f, width, height);
            }
            var routeColor = (State == HumanState.InTaxi) ? Color.Red : Color.LimeGreen;
            using (var routePen = new Pen(routeColor, 2))
            {
                routePen.DashPattern = new float[] { 6, 6 };
                if (Path != null && Path.Count >= 2)
                {
                    var pts = new PointF[Path.Count];
                    for (var i = 0; i < Path.Count; i++)
                        pts[i] = new PointF(Path[i].X * scaleX, Path[i].Y * scaleY);
                    g.DrawLines(routePen, pts);
                }
            }
            var destX = DestinationX * scaleX;
            var destY = DestinationY * scaleY;
            if (State == HumanState.Waiting)
            {
                var markerSize = 12 * scaleX;
                using (var markerPen = new Pen(Color.Green, 2))
                {
                    g.DrawEllipse(markerPen, destX - markerSize / 2f, destY - markerSize / 2f, markerSize, markerSize);
                }
            }
            else if (State == HumanState.InTaxi)
            {
                var markerSize = 18 * scaleX;
                using (var brush = new SolidBrush(Color.FromArgb(200, Color.Yellow)))
                {
                    g.FillEllipse(brush, destX - markerSize / 2f, destY - markerSize / 2f, markerSize, markerSize);
                }
                using (var ringPen = new Pen(Color.Orange, 3))
                {
                    g.DrawEllipse(ringPen, destX - markerSize / 2f, destY - markerSize / 2f, markerSize, markerSize);
                }
                using (var font = new Font("Arial", 12 * scaleX, FontStyle.Bold))
                {
                    g.DrawString("↓", font, Brushes.Red, destX - 6 * scaleX, destY - 25 * scaleY);
                }
            }
        }
    }

    internal static class Pathfinding
    {
        public const int CellSize = 10;

        public const float InflateWallsBy = 12f;

        public static List<PointF> FindPathBfsManhattan(Size originalSize, List<Wall> walls, PointF startWorld, PointF goalWorld)
        {
            var cols = (int)Math.Ceiling(originalSize.Width / (float)CellSize);
            var rows = (int)Math.Ceiling(originalSize.Height / (float)CellSize);
            var walkable = new bool[cols, rows];
            for (var x = 0; x < cols; x++)
                for (var y = 0; y < rows; y++)
                    walkable[x, y] = true;
            BlockWalls(walkable, walls, cols, rows);
            var start = WorldToCell(startWorld, cols, rows);
            var goal = WorldToCell(goalWorld, cols, rows);
            start = FindNearestWalkable(start, walkable);
            goal = FindNearestWalkable(goal, walkable);
            if (start.X < 0 || goal.X < 0) return new List<PointF>();
            var cellPath = Bfs4Dir(start, goal, walkable);
            if (cellPath.Count == 0) return new List<PointF>();
            var worldPath = new List<PointF>(cellPath.Count);
            foreach (var c in cellPath)
                worldPath.Add(CellToWorldCenter(c.X, c.Y));
            return SimplifyCollinear(worldPath);
        }

        private static void BlockWalls(bool[,] walkable, List<Wall> walls, int cols, int rows)
        {
            foreach (var w in walls)
            {
                var rect = new RectangleF(
                    w.OriginalX - InflateWallsBy,
                    w.OriginalY - InflateWallsBy,
                    w.OriginalWidth + InflateWallsBy * 2,
                    w.OriginalHeight + InflateWallsBy * 2);
                var x0 = FindLimitToRange((int)Math.Floor(rect.Left / CellSize), 0, cols - 1);
                var x1 = FindLimitToRange((int)Math.Floor(rect.Right / CellSize), 0, cols - 1);
                var y0 = FindLimitToRange((int)Math.Floor(rect.Top / CellSize), 0, rows - 1);
                var y1 = FindLimitToRange((int)Math.Floor(rect.Bottom / CellSize), 0, rows - 1);
                for (var x = x0; x <= x1; x++)
                    for (var y = y0; y <= y1; y++)
                        walkable[x, y] = false;
            }
        }

        private struct Cell : IEquatable<Cell>
        {
            public int X, Y;
            public Cell(int x, int y) { X = x; Y = y; }
            public bool Equals(Cell other) => X == other.X && Y == other.Y;
            public override int GetHashCode() => (X * 73856093) ^ (Y * 19349663);
        }

        private static List<Cell> Bfs4Dir(Cell start, Cell goal, bool[,] walkable)
        {
            var cols = walkable.GetLength(0);
            var rows = walkable.GetLength(1);
            var q = new Queue<Cell>();
            var prev = new Dictionary<Cell, Cell>(4096);
            var visited = new bool[cols, rows];
            q.Enqueue(start);
            visited[start.X, start.Y] = true;
            var dx = new[] { 1, -1, 0, 0 };
            var dy = new[] { 0, 0, 1, -1 };
            while (q.Count > 0)
            {
                var cur = q.Dequeue();
                if (cur.Equals(goal))
                    return Reconstruct(goal, start, prev);
                for (var i = 0; i < 4; i++)
                {
                    var nx = cur.X + dx[i];
                    var ny = cur.Y + dy[i];
                    if (nx < 0 || ny < 0 || nx >= cols || ny >= rows) continue;
                    if (visited[nx, ny]) continue;
                    if (!walkable[nx, ny]) continue;
                    visited[nx, ny] = true;
                    var next = new Cell(nx, ny);
                    prev[next] = cur;
                    q.Enqueue(next);
                }
            }
            return new List<Cell>();
        }

        private static List<Cell> Reconstruct(Cell goal, Cell start, Dictionary<Cell, Cell> prev)
        {
            var path = new List<Cell>();
            var cur = goal;
            path.Add(cur);
            while (!cur.Equals(start))
            {
                if (!prev.TryGetValue(cur, out var p))
                    return new List<Cell>();
                cur = p;
                path.Add(cur);
            }
            path.Reverse();
            return path;
        }

        private static Cell FindNearestWalkable(Cell start, bool[,] walkable)
        {
            var cols = walkable.GetLength(0);
            var rows = walkable.GetLength(1);
            start = new Cell(FindLimitToRange(start.X, 0, cols - 1), FindLimitToRange(start.Y, 0, rows - 1));
            if (walkable[start.X, start.Y]) return start;
            var q = new Queue<Cell>();
            var visited = new bool[cols, rows];
            q.Enqueue(start);
            visited[start.X, start.Y] = true;
            var dx = new[] { 1, -1, 0, 0 };
            var dy = new[] { 0, 0, 1, -1 };
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                for (var i = 0; i < 4; i++)
                {
                    var nx = c.X + dx[i];
                    var ny = c.Y + dy[i];
                    if (nx < 0 || ny < 0 || nx >= cols || ny >= rows) continue;
                    if (visited[nx, ny]) continue;
                    visited[nx, ny] = true;
                    if (walkable[nx, ny]) return new Cell(nx, ny);
                    q.Enqueue(new Cell(nx, ny));
                }
            }

            return new Cell(-1, -1);
        }

        private static Cell WorldToCell(PointF p, int cols, int rows)
        {
            var x = FindLimitToRange((int)(p.X / CellSize), 0, cols - 1);
            var y = FindLimitToRange((int)(p.Y / CellSize), 0, rows - 1);
            return new Cell(x, y);
        }

        private static PointF CellToWorldCenter(int cx, int cy)
        {
            var x = cx * CellSize + CellSize / 2f;
            var y = cy * CellSize + CellSize / 2f;
            return new PointF(x, y);
        }

        private static List<PointF> SimplifyCollinear(List<PointF> path)
        {
            if (path.Count <= 2) return path;
            var result = new List<PointF> { path[0] };
            for (var i = 1; i < path.Count - 1; i++)
            {
                var a = result[result.Count - 1];
                var b = path[i];
                var c = path[i + 1];
                var ab = new PointF(b.X - a.X, b.Y - a.Y);
                var bc = new PointF(c.X - b.X, c.Y - b.Y);
                var cross = ab.X * bc.Y - ab.Y * bc.X;
                if (Math.Abs(cross) > 0.001f)
                    result.Add(b);
            }
            result.Add(path[path.Count - 1]);
            return result;
        }

        private static int FindLimitToRange(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}


