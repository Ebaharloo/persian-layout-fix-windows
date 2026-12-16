using System;
using System.Collections.Generic;
using System.Text;

namespace PersianLayoutFix
{
    enum ConvertMode { Auto, FaToEn, EnToFa }

    static class Converter
    {
        public static ConvertMode ForcedMode = ConvertMode.Auto;
        public static DateTime ForcedUntil = DateTime.MinValue;

        static readonly Dictionary<char, char> EnToFa = new Dictionary<char, char>
        {
            {'q','ض'},{'w','ص'},{'e','ث'},{'r','ق'},{'t','ف'},{'y','غ'},{'u','ع'},
            {'i','ه'},{'o','خ'},{'p','ح'},{'a','ش'},{'s','س'},{'d','ی'},{'f','ب'},
            {'g','ل'},{'h','ا'},{'j','ت'},{'k','ن'},{'l','م'},{'m','ئ'},{'n','د'},
            {'z','ظ'},{'x','ط'},{'c','ز'},{'v','ر'},{'b','ذ'},
            {';','ک'},{'\'','گ'},{'[','ج'},{']','چ'},{'\\','پ'},
            {',','و'},{'.','.'},{'/','/'},{'-','-'},{'=','='},{'`','÷'},
            {'(',')'},{'1','1'},{'2','2'},{'3','3'},{'4','4'},{'5','5'},{'6','6'},
            {'7','7'},{'8','8'},{'9','9'},{'0','0'},{' ',' '},
        };

        static readonly Dictionary<char, char> FaToEn = BuildReverse();

        static Dictionary<char, char> BuildReverse()
        {
            var map = new Dictionary<char, char>();
            foreach (var kv in EnToFa)
                map[kv.Value] = kv.Key; // last writer wins for collisions
            // Self-mapping entries above map digits/punctuation to themselves, so the reverse
            // map gets Latin keys. Add explicit Persian forms written by real Persian keyboards.
            map['\u06F0'] = '0'; map['\u06F1'] = '1'; map['\u06F2'] = '2';
            map['\u06F3'] = '3'; map['\u06F4'] = '4'; map['\u06F5'] = '5';
            map['\u06F6'] = '6'; map['\u06F7'] = '7'; map['\u06F8'] = '8';
            map['\u06F9'] = '9';
            map['\u06D4'] = '.'; // Persian full stop
            return map;
        }

        public static ConvertMode EffectiveMode()
        {
            return DateTime.UtcNow <= ForcedUntil ? ForcedMode : ConvertMode.Auto;
        }

        public static string Convert(string text)
        {
            var mode = EffectiveMode();
            bool persian = false;
            foreach (char c in text)
                if (c >= '\u0600' && c <= '\u06FF') { persian = true; break; }

            bool toFa = mode == ConvertMode.EnToFa || (mode == ConvertMode.Auto && !persian);
            var sb = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                if (toFa)
                {
                    char key = char.ToLowerInvariant(c);
                    sb.Append(EnToFa.TryGetValue(key, out var v) ? v : c);
                }
                else
                {
                    sb.Append(FaToEn.TryGetValue(c, out var v) ? v : c);
                }
            }
            return sb.ToString();
        }
    }
}
