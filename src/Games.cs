using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace KeroDesk
{
    internal sealed partial class Companion
    {
        Action endGame;

        void Games()
        {
            Heading("Games");
            ActionButton("Rock Paper Scissors", delegate { Layout("Play"); });
            ActionButton("Reaction time", ReactionGame);
            ActionButton("Tic-tac-toe", TicTacToe);
            ActionButton("Memory challenge", delegate { MemoryGame(false); });
            ActionButton("Guess the number", GuessingGame);
            ActionButton("Simon says", delegate { OpenGestureGame(false); });
            ActionButton("Hand gesture challenge", delegate { OpenGestureGame(true); });
            ActionButton("Staring contest", StaringGame);
            ActionButton("Daily challenge", delegate { MemoryGame(true); });
        }

        void RecordGame(string game, string result, string details)
        {
            profile.GameHistory.Add(new GameRecord { Played = DateTime.UtcNow, Game = game, Result = result, Details = details });
            profile.Experience += result == "Win" || result == "Complete" ? 8 : 2;
            Save();
        }

        void GamePage(string title)
        {
            Layout("Games");
            page.Children.Clear();
            Heading(title);
            ActionButton("Back to games", delegate { Layout("Games"); });
        }

        void ReactionGame()
        {
            GamePage("Reaction time");
            var status = Copy("Wait for the signal, then press the button as quickly as you can.", 20);
            var timer = new DispatcherTimer();
            var watch = new Stopwatch();
            endGame = timer.Stop;
            int state = 0;
            Button response = null;
            response = ButtonFor("Get ready", delegate
            {
                if (state == 0)
                {
                    state = 1;
                    status.Text = "Wait…";
                    response.Content = "Wait";
                    timer.Interval = TimeSpan.FromMilliseconds(random.Next(1250, 4200));
                    timer.Start();
                }
                else
                {
                    timer.Stop();
                    if (state == 1) status.Text = "Too soon. Try again.";
                    else
                    {
                        watch.Stop();
                        long milliseconds = watch.ElapsedMilliseconds;
                        status.Text = milliseconds + " ms";
                        RecordGame("Reaction time", "Complete", status.Text);
                    }
                    state = 0;
                    response.Content = "Try again";
                }
            });
            timer.Tick += delegate
            {
                timer.Stop();
                state = 2;
                status.Text = "Now!";
                response.Content = "Press now";
                watch.Restart();
            };
            response.HorizontalAlignment = HorizontalAlignment.Left;
            page.Children.Add(response);
        }

        void TicTacToe()
        {
            GamePage("Tic-tac-toe");
            var difficulty = Choices("Difficulty", "Balanced", "Easy", "Balanced", "Expert");
            var board = new int[9];
            var tiles = new Button[9];
            var boardGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Rows = 3, Width = 225, Height = 225,
                HorizontalAlignment = HorizontalAlignment.Left };
            var status = Copy("Your turn. You play X.", 19);
            bool done = false;
            Action update = delegate
            {
                for (int square = 0; square < tiles.Length; square++)
                {
                    tiles[square].Content = board[square] == 1 ? "X" : board[square] == 2 ? "O" : " ";
                    tiles[square].IsEnabled = !done && board[square] == 0;
                }
            };
            for (int square = 0; square < tiles.Length; square++)
            {
                int index = square;
                tiles[square] = ButtonFor(" ", delegate
                {
                    if (done || board[index] != 0) return;
                    board[index] = 1;
                    if (TicResult(board) == 0)
                    {
                        var options = Enumerable.Range(0, 9).Where(move => board[move] == 0).ToArray();
                        int selected = options[random.Next(options.Length)];
                        if (difficulty.SelectedIndex == 2 || difficulty.SelectedIndex == 1 && random.Next(3) != 0)
                            selected = TicBest(board, options);
                        board[selected] = 2;
                    }
                    int result = TicResult(board);
                    done = result != 0;
                    update();
                    if (!done) return;
                    status.Text = result == 1 ? "You win!" : result == 2 ? "Kero-chan wins!" : "It's a draw.";
                    RecordGame("Tic-tac-toe", result == 1 ? "Win" : result == 2 ? "Loss" : "Draw", (string)difficulty.SelectedItem);
                    StartMotion(result == 1 ? "Wave" : "Celebrate");
                });
                tiles[square].FontSize = 26;
                System.Windows.Automation.AutomationProperties.SetName(tiles[square], "Row " + (index / 3 + 1) + ", column " + (index % 3 + 1));
                boardGrid.Children.Add(tiles[square]);
            }
            page.Children.Add(boardGrid);
            ActionButton("New board", delegate
            {
                Array.Clear(board, 0, board.Length);
                done = false;
                status.Text = "Your turn. You play X.";
                update();
            });
        }

        static readonly int[][] Lines = {
            new[] { 0, 1, 2 }, new[] { 3, 4, 5 }, new[] { 6, 7, 8 }, new[] { 0, 3, 6 },
            new[] { 1, 4, 7 }, new[] { 2, 5, 8 }, new[] { 0, 4, 8 }, new[] { 2, 4, 6 }
        };

        internal static int TicResult(int[] board)
        {
            foreach (var line in Lines)
                if (board[line[0]] != 0 && board[line[0]] == board[line[1]] && board[line[1]] == board[line[2]])
                    return board[line[0]];
            return board.All(cell => cell != 0) ? 3 : 0;
        }

        internal static int TicBest(int[] board, int[] choices)
        {
            return choices.OrderByDescending(index =>
            {
                board[index] = 2;
                int value = Minimax(board, false, 0);
                board[index] = 0;
                return value;
            }).First();
        }

        static int Minimax(int[] board, bool opponent, int depth)
        {
            int result = TicResult(board);
            if (result != 0) return result == 2 ? 10 - depth : result == 1 ? depth - 10 : 0;
            int value = opponent ? -100 : 100;
            for (int index = 0; index < board.Length; index++)
            {
                if (board[index] != 0) continue;
                board[index] = opponent ? 2 : 1;
                int outcome = Minimax(board, !opponent, depth + 1);
                board[index] = 0;
                value = opponent ? Math.Max(value, outcome) : Math.Min(value, outcome);
            }
            return value;
        }

        void GuessingGame()
        {
            GamePage("Guess the number");
            Copy("Kero-chan is thinking of a number from 1 to 100.");
            var guess = Input("Your guess");
            var status = Copy("");
            int answer = random.Next(1, 101);
            int attempts = 0;
            bool done = false;
            Action submit = delegate
            {
                int value;
                if (done) return;
                if (!int.TryParse(guess.Text, out value) || value < 1 || value > 100)
                { status.Text = "Enter a whole number between 1 and 100."; return; }
                attempts++;
                if (value == answer)
                {
                    done = true;
                    status.Text = "Correct. You found it in " + attempts + (attempts == 1 ? " guess." : " guesses.");
                    RecordGame("Guess the number", "Win", status.Text);
                    StartMotion("Celebrate");
                }
                else status.Text = value < answer ? "Higher. Dig a little deeper!" : "Lower. Those numbers can’t jump that high.";
                guess.SelectAll();
            };
            guess.KeyDown += delegate(object sender, System.Windows.Input.KeyEventArgs args)
            {
                if (args.Key == System.Windows.Input.Key.Enter) submit();
            };
            ActionButton("Submit guess", submit);
            ActionButton("New number", GuessingGame);
        }

        void MemoryGame(bool daily)
        {
            string title = daily ? "Daily challenge" : "Memory challenge";
            GamePage(title);
            var day = DateTime.Today;
            if (daily && profile.GameHistory.Any(entry => entry.Game == title && entry.Result == "Complete" &&
                entry.Played.ToLocalTime().Date == day))
            { Copy("Today's pattern is complete."); return; }

            var numbers = new List<int>();
            var source = daily ? new Random(day.Year * 400 + day.DayOfYear) : random;
            var timer = new DispatcherTimer();
            endGame = timer.Stop;
            var status = Copy("Watch the pattern. Repeat it after the last number.", 20);
            var buttons = new Button[4];
            var pad = new WrapPanel();
            var start = ButtonFor("Show pattern", delegate { });
            start.HorizontalAlignment = HorizontalAlignment.Left;
            page.Children.Add(start);
            page.Children.Add(pad);
            int read = 0, show = 0;
            int roundLength = daily ? 4 : 2;
            bool accepting = false;
            Action next = delegate
            {
                start.IsEnabled = false;
                accepting = false;
                foreach (var button in buttons) button.IsEnabled = false;
                while (numbers.Count < roundLength) numbers.Add(source.Next(0, 4));
                show = 0;
                read = 0;
                status.Text = "Watch…";
                timer.Interval = TimeSpan.FromMilliseconds(680);
                timer.Start();
            };
            start.Click += delegate { next(); };
            timer.Tick += delegate
            {
                if (show / 2 >= numbers.Count)
                {
                    timer.Stop();
                    accepting = true;
                    status.Text = "Repeat the pattern.";
                    foreach (var button in buttons) button.IsEnabled = true;
                    return;
                }
                status.Text = show % 2 == 0 ? (numbers[show / 2] + 1).ToString() : "·";
                timer.Interval = TimeSpan.FromMilliseconds(show % 2 == 0 ? 630 : 170);
                show++;
            };
            for (int index = 0; index < buttons.Length; index++)
            {
                int selected = index;
                buttons[index] = ButtonFor((index + 1).ToString(), delegate
                {
                    if (!accepting) return;
                    if (numbers[read++] != selected)
                    {
                        accepting = false;
                        foreach (var button in buttons) button.IsEnabled = false;
                        status.Text = "Pattern missed. Try again.";
                        if (!daily) { numbers.Clear(); roundLength = 2; }
                        start.IsEnabled = true;
                        return;
                    }
                    if (read < numbers.Count) { status.Text = read + " of " + numbers.Count; return; }
                    accepting = false;
                    foreach (var button in buttons) button.IsEnabled = false;
                    RecordGame(title, "Complete", numbers.Count + " steps");
                    status.Text = "Pattern complete.";
                    StartMotion("Celebrate");
                    roundLength++;
                    start.IsEnabled = !daily;
                });
                buttons[index].IsEnabled = false;
                pad.Children.Add(buttons[index]);
            }
        }

        void StaringGame()
        {
            GamePage("Staring contest");
            if (!safeMode && !profile.CameraDisabled) ActionButton("Play with webcam", FaceStaringGame);
            Copy("Manual mode. Look at Kero-chan and press “I blinked” as soon as you blink.");
            var status = Copy("Ready?", 20);
            var watch = new Stopwatch();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(125) };
            endGame = timer.Stop;
            Button button = null;
            int goal = 0;
            button = ButtonFor("Start staring", delegate
            {
                if (watch.IsRunning)
                {
                    watch.Stop(); timer.Stop();
                    status.Text = "Kero-chan wins. You lasted " + watch.Elapsed.TotalSeconds.ToString("0.0") + " seconds.";
                    RecordGame("Staring contest", "Loss", status.Text);
                    button.Content = "Try again";
                }
                else
                {
                    goal = random.Next(5, 16);
                    status.Text = "Stare…";
                    watch.Restart(); timer.Start();
                    button.Content = "I blinked";
                }
            });
            timer.Tick += delegate
            {
                if (watch.Elapsed.TotalSeconds < goal) return;
                watch.Stop(); timer.Stop();
                status.Text = "Kero-chan blinked first. You win!";
                RecordGame("Staring contest", "Win", goal + " seconds");
                button.Content = "Try again";
            };
            button.HorizontalAlignment = HorizontalAlignment.Left;
            page.Children.Add(button);
        }
    }
}
