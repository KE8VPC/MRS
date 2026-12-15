using System.IO;
namespace MRS;
// 0.58.0: radio ID <-> talkgroup tracking (last TG, times, TG -> radios, alias suggestion).
internal static class IdsTrackingTests
{
    internal static void Run(Action<bool, string> check)
    {
        string file = Path.Combine(Path.GetTempPath(), "mrs-ids-track-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var book = new IdsBook(file); string sys = "P25 · BEE00-348"; var t = DateTimeOffset.Now.Date.AddHours(9);
            book.Label(sys, "Talkgroup", "5505", "LACP"); book.Label(sys, "Talkgroup", "5521", "Fire");
            book.Observe(sys, "Radio", "690777", 774556250, new DateTimeOffset(t), "TG 5505");
            book.Observe(sys, "Radio", "690777", 774556250, new DateTimeOffset(t.AddMinutes(5)), "TG 5505");
            book.Observe(sys, "Radio", "690777", 774556250, new DateTimeOffset(t.AddMinutes(10)), "TG 5521");
            book.Observe(sys, "Radio", "690781", 774556250, new DateTimeOffset(t.AddMinutes(2)), "TG 5505");
            var radio = book.Find(sys, "Radio", "690777")!; book.Describe(radio);
            check(radio.LastTg == "Fire (5521) " + t.AddMinutes(10).ToString("HH:mm") && radio.RelatedView.StartsWith("Fire (5521) ") && radio.RelatedView.Contains("LACP (5505) " + t.AddMinutes(5).ToString("HH:mm")),
                "A radio shows its last talkgroup and each talkgroup's last-heard time, with talkgroup aliases, newest first");
            var on = book.RadiosOn(sys, "5505");
            check(on.Length == 2 && on[0].Radio == "690777" && on[0].Times == 2 && on[1].Radio == "690781", "Selecting a talkgroup lists the radios heard on it, newest first, with counts");
            check(book.SuggestAlias(radio) == "LACP " && book.SuggestAlias(book.Find(sys, "Talkgroup", "5505")!) == "", "Naming a radio starts from the alias of its most-used talkgroup");
            book.Save(); var again = new IdsBook(file); var back = again.Find(sys, "Radio", "690777");
            check(back?.RelatedLog is { Count: 2 } log && log["TG 5505"].Count == 2, "Per-talkgroup history is saved with the IDs list");
        }
        finally { try { File.Delete(file); } catch (IOException) { } }
    }
}