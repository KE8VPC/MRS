using System.Globalization;
namespace MRS;

// Friendly names for band-plan folders (UI audit #4/#35): "reference/nifog" -> "CISA NIFOG 2.02",
// "p25/BEE00-348/site-001-018" -> "P25 BEE00-348 · RFSS 1 site 18". The folder id stays the key everywhere.
internal static class PlanNames
{
    internal static string Friendly(string plan)
    {
        string p=plan.Replace('\\','/').Trim('/');
        switch(p.ToLowerInvariant())
        {
            case "reference/us": return "U.S. reference allocations";
            case "reference/arrl": return "ARRL band plan";
            case "reference/nifog": return "CISA NIFOG 2.02";
            case "reference/tv": return "TV channels";
            case "reference/railroad": return "Railroad (AAR)";
        }
        var parts=p.Split('/',StringSplitOptions.RemoveEmptyEntries);
        if(parts.Length==3&&parts[0].Equals("p25",StringComparison.OrdinalIgnoreCase))
        {
            var site=parts[2].Split('-');
            if(site.Length==3&&site[0].Equals("site",StringComparison.OrdinalIgnoreCase)&&int.TryParse(site[1],out int rfss)&&int.TryParse(site[2],out int number))
                return $"P25 {parts[1]} · RFSS {rfss} site {number}";
            return $"P25 {parts[1]} · {Words(parts[2])}";
        }
        return string.Join(" · ",parts.Select(Words));
    }
    internal static string Group(string plan)
    {
        string p=plan.Replace('\\','/').ToLowerInvariant();
        if(p.StartsWith("reference/railroad")||p.StartsWith("railroad"))return "Railroad";
        if(p.StartsWith("reference/"))return "Reference";
        if(p.StartsWith("p25/"))return "P25 sites (collected)";
        return "Custom";
    }
    internal static int GroupOrder(string group)=>group switch{"Reference"=>0,"Custom"=>1,"P25 sites (collected)"=>2,"Railroad"=>3,_=>4};
    private static string Words(string part)
    {
        string text=part.Replace('_',' ').Replace('-',' ').Trim();
        var words=text.Split(' ',StringSplitOptions.RemoveEmptyEntries).ToList();
        if(words.Count>1&&words[0].All(char.IsDigit))words.RemoveAt(0);
        return string.Join(" ",words.Select(w=>w.Length<=4&&w.All(char.IsLetter)&&w is not ("and" or "the" or "of")?w.ToUpperInvariant():CultureInfo.InvariantCulture.TextInfo.ToTitleCase(w)));
    }
}
