using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
namespace FarmConnect.Services;

public record GuideChunk(string Document, string Question, string Answer);
public record GuideHit(GuideChunk Chunk, double Score);

/// <summary>
/// The retrieval half of RAG: reads the PDF guides, splits them into one chunk per "Q: ... A: ..." section,
/// and ranks chunks with BM25 keyword search. Restart the app after changing a PDF.
/// </summary>
public class KnowledgeBase
{
    const double K1 = 1.4, B = 0.7, MinCoverage = 0.6, MinScore = 1.0;

    static readonly HashSet<string> Stop = new((
        "a an the is are am was be been do doe did i my me we our you your he she it its they them this that these those " +
        "how what when where which who whom why can could will would should shall may might must to of in on for and or " +
        "with from by at as if about into than then there here any some please tell explain show give want need " +
        "work get use using farmconnect have ha had not no so just also").Split(' '));

    readonly Lazy<List<(GuideChunk Chunk, List<string> Terms)>> _index;

    public KnowledgeBase(IWebHostEnvironment env, ILogger<KnowledgeBase> log)
    {
        var folder = Path.Combine(env.ContentRootPath, "AI", "KnowledgeBase");
        _index = new(() => Load(folder, log));
    }

    public int Count => _index.Value.Count;

    static List<(GuideChunk, List<string>)> Load(string folder, ILogger log)
    {
        var list = new List<(GuideChunk, List<string>)>();
        if (!Directory.Exists(folder)) { log.LogWarning("Knowledge base folder not found: {Folder}", folder); return list; }
        foreach (var file in Directory.GetFiles(folder, "*.pdf").OrderBy(f => f))
        {
            try
            {
                using var pdf = PdfDocument.Open(file);
                var text = string.Join(" ", pdf.GetPages().Select(p => ContentOrderTextExtractor.GetText(p)));
                var name = Path.GetFileNameWithoutExtension(file).Replace('_', ' ');
                foreach (var c in Split(name, text))
                {
                    var q = Tokens(c.Question);
                    list.Add((c, q.Concat(q).Concat(Tokens(c.Answer)).ToList())); // question words count double
                }
            }
            catch (Exception e) { log.LogWarning("Could not read guide {File}: {Message}", Path.GetFileName(file), e.Message); }
        }
        log.LogInformation("Knowledge base ready: {Count} sections", list.Count);
        return list;
    }

    public static IEnumerable<GuideChunk> Split(string document, string text)
    {
        var flat = Regex.Replace(text ?? "", @"\s+", " ");
        foreach (var part in flat.Split("Q:", StringSplitOptions.RemoveEmptyEntries).Skip(flat.StartsWith("Q:") ? 0 : 1))
        {
            var i = part.IndexOf("A:", StringComparison.Ordinal);
            if (i < 0) continue;
            yield return new GuideChunk(document, part[..i].Trim(), part[(i + 2)..].Trim());
        }
    }

    public static List<string> Tokens(string s) =>
        Regex.Matches((s ?? "").ToLowerInvariant(), "[a-z0-9]+").Select(m => Stem(m.Value)).Where(t => !Stop.Contains(t)).ToList();

    static string Stem(string w)
    {
        if (w.Length > 5 && w.EndsWith("ing"))
        {
            w = w[..^3];
            if (w.Length > 2 && w[^1] == w[^2] && !"ls".Contains(w[^1])) w = w[..^1]; // bidding -> bid
            return w;
        }
        return w.Length > 3 && w.EndsWith('s') && !w.EndsWith("ss") ? w[..^1] : w;
    }

    /// <summary>Returns an empty list when the guides do not cover the question.</summary>
    public List<GuideHit> Search(string question, int top = 3)
    {
        var docs = _index.Value;
        var query = Tokens(question).Distinct().ToList();
        if (docs.Count == 0 || query.Count == 0) return new();

        var avgLen = docs.Average(d => d.Terms.Count);
        var idf = query.ToDictionary(t => t, t =>
        {
            var n = docs.Count(d => d.Terms.Contains(t));
            return Math.Log(1 + (docs.Count - n + 0.5) / (n + 0.5));
        });

        var hits = docs.Select(d =>
        {
            double score = 0; var matched = 0;
            foreach (var t in query)
            {
                var tf = d.Terms.Count(x => x == t);
                if (tf == 0) continue;
                matched++;
                score += idf[t] * tf * (K1 + 1) / (tf + K1 * (1 - B + B * d.Terms.Count / avgLen));
            }
            return (Hit: new GuideHit(d.Chunk, score), Coverage: matched / (double)query.Count);
        })
        .Where(x => x.Coverage >= MinCoverage && x.Hit.Score >= MinScore)
        .OrderByDescending(x => x.Coverage).ThenByDescending(x => x.Hit.Score)
        .Select(x => x.Hit).Take(top).ToList();

        return hits.Where(h => h.Score >= hits[0].Score * 0.5).ToList();
    }
}
