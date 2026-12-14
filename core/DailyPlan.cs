using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using static Ritmo.Data;

namespace Ritmo
{
    public static class DailyPlan
    {
        public static int Minute(string value)
        {
            if (!TimeSpan.TryParseExact(value, @"hh\:mm", CultureInfo.InvariantCulture, out var time))
                throw new ArgumentException(L("Use 24-hour time, such as 08:30.", "Use o formato de 24 horas, como 08:30."));
            return (int)time.TotalMinutes;
        }
        public static void Validate(Plan p)
        {
            if (p.randomTime)
                Need(Minute(p.start) <= Minute(p.end),
                    L("The start must not be later than the end. Use a single calendar day.",
                      "O início não pode ser posterior ao fim. Use o mesmo dia."));
            if (p.randomCount)
                Need(p.minimum >= 1 && p.minimum <= p.maximum && p.maximum <= 19980,
                    L("Choose a daily range from 1 to 19,980. The minimum cannot exceed the maximum.",
                      "Escolha um intervalo entre 1 e 19.980. O mínimo não pode superar o máximo."));
        }
        public static bool Due(Plan p, DateTime now)
        {
            int minute = now.Hour * 60 + now.Minute;
            return p.daily && (p.randomTime
                ? minute >= Minute(p.start) && minute <= Minute(p.end)
                : minute >= Minute(p.time));
        }

        // A repeatable daily draw. No database, network call or clock polling is needed.
        static uint Draw(Plan plan, string day, string purpose)
        {
            string source = string.Join("\n", Environment.MachineName, Environment.UserName,
                plan.path.TrimEnd('\\','/').ToUpperInvariant(), plan.branch, day, purpose);
            using (var sha = SHA256.Create())
                return BitConverter.ToUInt32(sha.ComputeHash(Utf8.GetBytes(source)), 0);
        }
        public static Dictionary<string,int> Counts(Plan p, string day)
        {
            if (!p.randomCount) return new Dictionary<string,int>(p.counts);
            Validate(p);
            int target = p.minimum + (int)(Draw(p,day,"count") % (uint)(p.maximum - p.minimum + 1));
            var result = new Dictionary<string,int>();
            var selected = Languages.Where(l=>p.counts.ContainsKey(l.id)).ToArray();
            int sum = p.counts.Values.Sum();
            int baseline = target >= selected.Length ? 1 : 0;
            int rest = target - baseline * selected.Length;
            // Systematic sampling keeps rounding fair while reaching the exact target.
            long carry = Draw(p,day,"split") % (uint)sum;
            foreach (var lang in selected)
            {
                carry += (long)p.counts[lang.id] * rest;
                result[lang.id] = baseline + (int)(carry / sum);
                carry %= sum;
            }
            return result;
        }
    }
}
