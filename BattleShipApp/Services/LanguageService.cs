namespace BattleShipApp.Services
{
    // Where each resource lives for the current language: Hebrew = resources/, English = resources/eng/.
    internal class LanguageService
    {
        public bool IsEnglish { get; set; }

        private string Folder => IsEnglish ? "resources/eng/" : "resources/";

        public string ImagePath(string file) => "/" + Folder + file;
        public string PackUri(string file) => "pack://application:,,,/" + Folder + file;
        public string MediaPath(string file) => Folder + file;
    }
}
