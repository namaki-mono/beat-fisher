using System;
using System.IO;
using System.Linq;
using BeatFisher.Content;
using BeatFisher.Fish;

namespace BeatFisher.Tools
{
    internal static class Program
    {
        private const string Usage =
            "Usage: dotnet run --project tools/BeatFisher.Tools -c Release -- <command> [--content FOLDER]\n" +
            "  validate           Checks the content files and says exactly what's wrong.\n" +
            "  ladder             Lists what unlocks at each level, and any level with nothing.\n" +
            "  sim [--fights N] [--seed N]\n" +
            "                     Sloppy player bots fight every rod. Prints catch rate and XP per minute against the Twig Rod.\n" +
            "  compat --game DIR [--dll PATH]\n" +
            "                     Checks the built DLL against another game install: every API it uses and every patch target\n" +
            "                     must exist there. Build against the oldest supported game, then check each newer one.\n" +
            "--content FOLDER merges override files from a folder over the built-in ones, as Developer Mode does\n" +
            "(balance.json, rods.json, baits.json, ladder.json, strings.csv), for example UserData/BeatFisher/Content.";

        private static int Main(string[] args)
        {
            string command = args.Length > 0 ? args[0] : null;
            if (command == "compat")
                return CompatCheck.Run(TextOption(args, "--game"),
                    TextOption(args, "--dll") ?? Path.Combine("BeatFisher", "bin", "Release", "BeatFisher.dll"));
            if (command != "validate" && command != "ladder" && command != "sim")
            {
                Console.WriteLine(Usage);
                return 1;
            }

            if (!LoadContent(TextOption(args, "--content"))) return 1;
            switch (command)
            {
                case "validate":
                    Console.WriteLine($"OK: {RodType.All.Count} rods, {Bait.All.Count} baits, {Ladder.Current.Entries.Count} ladder entries.");
                    break;
                case "ladder":
                    PrintLadder();
                    break;
                default:
                    FightSim.Run(IntOption(args, "--fights", 3000), IntOption(args, "--seed", 7));
                    break;
            }
            return 0;
        }

        private static bool LoadContent(string folder)
        {
            string Read(string file)
            {
                string path = folder == null ? null : Path.Combine(folder, file);
                return path != null && File.Exists(path) ? File.ReadAllText(path) : null;
            }

            if (folder != null && !Directory.Exists(folder))
            {
                Console.WriteLine($"There's no folder \"{folder}\".");
                return false;
            }
            if (ContentDb.TryApply(Read("balance.json"), Read("rods.json"), Read("baits.json"), Read("ladder.json"), Read("strings.csv"), out var errors))
                return true;
            foreach (string error in errors) Console.WriteLine(error);
            Console.WriteLine($"{errors.Count} error(s).");
            return false;
        }

        private static void PrintLadder()
        {
            string Name(string id) => Unlockables.Find(id)?.UnlockName ?? id;
            var entries = Ladder.Current.Entries;

            Console.WriteLine("Starters: " + string.Join(", ", entries.Where(e => e.unlock == Unlock.Starter).Select(e => Name(e.id))));
            var byLevel = entries.Where(e => e.unlock != Unlock.Starter && e.unlock.Milestone == null).ToLookup(e => e.unlock.Level);
            int total = 0;
            for (int level = 2; level <= byLevel.Max(g => g.Key); level++)
            {
                total += BeatFisher.Data.XpRules.XpForLevel(level - 1);
                string unlocks = byLevel[level].Any() ? string.Join(", ", byLevel[level].Select(e => $"{Name(e.id)} ({e.id.Split(':')[0]})")) : "!! nothing unlocks here";
                Console.WriteLine($"  Lv {level,2}  {total,6} XP  {unlocks}");
            }
            foreach (var goal in entries.Where(e => e.unlock.Milestone != null).GroupBy(e => e.unlock.Milestone))
                Console.WriteLine($"Milestone \"{goal.Key.Banner}\": {string.Join(", ", goal.Select(e => Name(e.id)))}");
        }

        private static string TextOption(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        private static int IntOption(string[] args, string name, int fallback) =>
            int.TryParse(TextOption(args, name), out int value) ? value : fallback;
    }
}
