using System.Windows.Media;

namespace BattleShipApp.Game
{
    // Everything the game logic needs from the screen. MainWindow implements it, so controllers never touch XAML.
    internal interface IGameView
    {
        // INTRO & PLACEMENT SCREENS
        Task ShowStandbyAsync();
        Task PlayIntroAsync();
        Task SkipIntroAsync();
        Task HidePlacementPromptAsync();
        void PlayPlacementVideo(string file);
        void HidePlacementVideo();
        void SetNotEnoughShipsVisible(bool visible);
        void ShowBoardLocked();
        Task RevealGameAsync(bool hidePlacementPrompt);
        bool IsGameScreenActive { get; }

        // CAPTAIN VIDEO
        void PlayCaptainVideo();

        // SCORE & CLOCK
        void ShowScore(int score, int delta);
        void ShowTime(TimeSpan time, bool pulse = false);

        // ENEMY BOARD (the grid the player attacks)
        void PaintBlock(int block, Brush brush);
        void PaintBlockImage(int block, string file);
        void PlayHit(int block, bool explosion, Action? onComplete);

        // FIX CLUE
        bool FixClueShown { get; }
        void SetFixClueShown(bool shown);
        Task AnimateFixClueAsync();

        // END GAME
        Task ShowTransitionAsync(TimeSpan duration);
        void ShowResult(bool win);

        // LANGUAGE
        void ApplyLanguage();
    }
}
