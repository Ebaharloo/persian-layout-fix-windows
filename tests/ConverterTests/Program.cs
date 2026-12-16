using System.Diagnostics;
using System.Text;
using PersianLayoutFix;

int failed = 0;
var enc = new UnicodeEncoding(false, false);

void Check(string label, string input, string expected)
{
    Converter.ForcedMode = ConvertMode.Auto;
    Converter.ForcedUntil = DateTime.MinValue;
    var actual = Converter.Convert(input);
    bool ok = actual == expected;
    if (!ok) failed++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {label}  in={B64(input)} got={B64(actual)} want={B64(expected)}");
}

string B64(string s) => Convert.ToBase64String(enc.GetBytes(s));

// Build expected from the source mapping as code points, so console/file encoding cannot mangle it.
// s -> \u0633, l -> \u0645, d -> \u06cc, t -> \u0641, e -> \u062b, h -> \u0627
string en = "sld";
string fa = new string(new[] { '\u0633', '\u0645', '\u06cc' });
Check("english -> persian", en, fa);
Check("word with capital", en.ToUpperInvariant(), fa);
Check("persian -> english", fa, "sld");

// Mixed digits and punctuation stay put; unmapped letters are left untouched.
Check("mixed digits", "test123", new string(new[] { '\u0641', '\u062B', '\u0633', '\u0641' }) + "123");
Check("e maps to th", "e", "\u062B");
// Persian-Indic digits and the Persian full stop convert back to ASCII.
Check("persian digits", new string(new[] { '\u06F1', '\u06F2', '\u06F3' }), "123");
Check("persian full stop", "\u06D4", ".");
Check("mixed case preserved", "hello!", new string(new[] { '\u0627', '\u062B', '\u0645', '\u0645', '\u062E', '!' }));

// Forced direction with Persian input leaves it as-is.
Converter.ForcedMode = ConvertMode.FaToEn;
Converter.ForcedUntil = DateTime.UtcNow.AddSeconds(5);
var forced = Converter.Convert(fa);
Console.WriteLine($"{(forced == "sld" ? "PASS" : "FAIL")}  forced fa->en  got={B64(forced)}");
if (forced != "sld") failed++;
Converter.ForcedUntil = DateTime.MinValue;

// Speed: 200 KB of text should convert in well under a second.
var big = new string('a', 200_000);
var sw = Stopwatch.StartNew();
var result = Converter.Convert(big);
sw.Stop();
Console.WriteLine($"PERF  200,000 chars in {sw.ElapsedMilliseconds} ms, output length {result.Length}");
if (sw.ElapsedMilliseconds > 1000) failed++;

Console.WriteLine(failed == 0 ? "ALL TESTS PASSED" : $"{failed} TEST(S) FAILED");
Environment.Exit(failed == 0 ? 0 : 1);
