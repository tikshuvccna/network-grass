using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

// Unity IMGUI draws text left to right. Heb.Visual turns a logical Hebrew line (with numbers, Latin words and
// <color>/<b>/<size> rich-text tags) into the left-to-right character order that reads correctly right to left.
// A small subset of the Unicode bidi algorithm: right-to-left base, Latin and digit runs kept as they are.
public static class Heb
{
    abstract class Unit { public char Dir; }                 // 'R', 'L' (Latin), 'E' (number), 'N' (neutral), 'W' (white space)
    class Ch : Unit { public char C; }
    class Group : Unit { public string Open, Close; public List<Unit> Kids = new List<Unit>(); }

    static readonly Regex Tag = new Regex(@"<(/?)(color|b|i|size)(=[^>]*)?>");
    const string JoinL = "$%+.,:/#'x×";                       // glue that sticks to an adjacent number or Latin word

    static bool IsHeb(char c) => (c >= '֐' && c <= '׿') || (c >= 'יִ' && c <= 'ﭏ');
    public static bool HasHeb(string s) { if (s == null) return false; foreach (var c in s) if (IsHeb(c)) return true; return false; }

    static readonly Dictionary<string, string> cache = new Dictionary<string, string>();

    public static string Visual(string s)
    {
        if (string.IsNullOrEmpty(s) || !HasHeb(s)) return s;
        if (cache.TryGetValue(s, out var hit)) return hit;
        string res;
        if (s.IndexOf('\n') >= 0) { var lines = s.Split('\n'); for (int i = 0; i < lines.Length; i++) lines[i] = Visual(lines[i]); res = string.Join("\n", lines); }
        else res = Render(Parse(s));
        if (cache.Count > 4000) cache.Clear();
        cache[s] = res;
        return res;
    }

    static List<Unit> Parse(string s)
    {
        var root = new Group(); var stack = new Stack<Group>(); stack.Push(root);
        int i = 0;
        foreach (Match m in Tag.Matches(s))
        {
            for (; i < m.Index; i++) stack.Peek().Kids.Add(new Ch { C = s[i] });
            if (m.Groups[1].Value == "/") { if (stack.Count > 1) { var g = stack.Pop(); g.Close = m.Value; } }
            else { var g = new Group { Open = m.Value, Close = "" }; stack.Peek().Kids.Add(g); stack.Push(g); }
            i = m.Index + m.Length;
        }
        for (; i < s.Length; i++) stack.Peek().Kids.Add(new Ch { C = s[i] });
        while (stack.Count > 1) stack.Pop();
        return root.Kids;
    }

    static char Classify(Unit u)
    {
        if (u is Ch ch)
        {
            if (IsHeb(ch.C)) return 'R';
            if (char.IsWhiteSpace(ch.C)) return 'W';
            if (char.IsDigit(ch.C) || ch.C == '∞') return 'E';
            if (char.IsLetter(ch.C)) return 'L';
            return 'N';
        }
        var g = (Group)u; char d = 'N';
        foreach (var k in g.Kids) { char kd = Classify(k); if (kd == 'R') return 'R'; if (kd == 'L') d = 'L'; else if (kd == 'E' && d != 'L') d = 'E'; }
        return d;
    }

    static string Render(List<Unit> units)
    {
        int n = units.Count;
        for (int i = 0; i < n; i++) units[i].Dir = Classify(units[i]);
        // thousands separator: the game writes 1 000 000 with spaces. A single space between a digit and exactly
        // three digits belongs to the number (otherwise the groups swap places: "000 1")
        for (int i = 1; i + 3 < n; i++)
            if (IsCh(units[i], ' ') && IsDigit(units[i - 1]) && IsDigit(units[i + 1]) && IsDigit(units[i + 2]) && IsDigit(units[i + 3])
                && (i + 4 >= n || !IsDigit(units[i + 4])))
                units[i].Dir = 'E';
        // glue characters ($ + % . , : /) next to a number or Latin word become part of it
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < n; i++)
            {
                if (units[i].Dir != 'N' || !(units[i] is Ch c) || JoinL.IndexOf(c.C) < 0) continue;
                char l = i > 0 ? units[i - 1].Dir : ' ', r = i + 1 < n ? units[i + 1].Dir : ' ';
                if (l == 'L' || l == 'E') units[i].Dir = l; else if (r == 'L' || r == 'E') units[i].Dir = r;
            }
        // other neutrals: Latin only when Latin is on both sides, otherwise right to left
        for (int i = 0; i < n; i++)
        {
            if (units[i].Dir != 'N' && units[i].Dir != 'W') continue;
            int j = i; while (j < n && (units[j].Dir == 'N' || units[j].Dir == 'W')) j++;
            char before = i > 0 ? units[i - 1].Dir : 'R', after = j < n ? units[j].Dir : 'R';
            char d = before == 'L' && after == 'L' ? 'L' : 'R';
            for (int k = i; k < j; k++) units[k].Dir = d;
            i = j - 1;
        }
        // runs, right to left
        var runs = new List<List<Unit>>();
        for (int i = 0; i < n; i++)
        {
            if (runs.Count == 0 || runs[runs.Count - 1][0].Dir != units[i].Dir) runs.Add(new List<Unit>());
            runs[runs.Count - 1].Add(units[i]);
        }
        var sb = new StringBuilder();
        for (int r = runs.Count - 1; r >= 0; r--)
        {
            var run = runs[r];
            if (run[0].Dir != 'R') foreach (var u in run) Emit(sb, u, false);
            else for (int k = run.Count - 1; k >= 0; k--) Emit(sb, run[k], true);
        }
        return sb.ToString();
    }

    static void Emit(StringBuilder sb, Unit u, bool rtl)
    {
        if (u is Ch c) { sb.Append(rtl ? Mirror(c.C) : c.C); return; }
        var g = (Group)u;
        string inner;
        var plain = new StringBuilder(); bool simple = true;
        foreach (var k in g.Kids) { if (k is Ch kc) plain.Append(kc.C); else simple = false; }
        if (simple && !HasHeb(plain.ToString())) inner = plain.ToString();
        else inner = Render(g.Kids);
        sb.Append(g.Open).Append(inner).Append(g.Close);
    }

    static bool IsCh(Unit u, char c) => u is Ch ch && ch.C == c;
    static bool IsDigit(Unit u) => u is Ch ch && char.IsDigit(ch.C);

    static char Mirror(char c) => c switch { '(' => ')', ')' => '(', '[' => ']', ']' => '[', '<' => '>', '>' => '<', '{' => '}', '}' => '{', '«' => '»', '»' => '«', _ => c };
}
