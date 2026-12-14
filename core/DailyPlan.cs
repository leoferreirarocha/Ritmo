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
        // Integer quotas with bounded allocation. Keep every language when the total
        // permits it, then give each leftover unit to the largest fractional remainder.
        public static Dictionary<string,int> Split(Plan p, int target, bool fixedMode)
        {
            var ids=p.Selected();
            int ceiling=fixedMode ? 999 : 19980;
            Need(ids.Length>0 && target>=1 && target<=Math.Min(19980,ceiling*ids.Length),
                L("Choose a valid total for the selected languages.","Escolha um total válido para as linguagens."));
            var result=ids.ToDictionary(id=>id,id=>0);
            var rest=ids.Select((id,index)=>new { id, index, weight=p.Weight(id) }).ToList();
            Need(rest.All(x=>x.weight>=1 && x.weight<=999),L("Invalid weight.","Peso inválido."));
            if(target<ids.Length)
            {
                foreach(var item in rest.OrderByDescending(x=>x.weight).ThenBy(x=>x.index).Take(target))
                    result[item.id]=1;
                return result;
            }
            int left=target;
            while(rest.Count>0)
            {
                int sum=rest.Sum(x=>x.weight);
                var bound=rest.FirstOrDefault(x=>left*x.weight>ceiling*sum);
                int amount=ceiling;
                if(bound==null)
                {
                    bound=rest.FirstOrDefault(x=>left*x.weight<sum);
                    amount=1;
                }
                if(bound==null)
                {
                    int quota=left;
                    foreach(var item in rest)
                    {
                        int n=quota*item.weight/sum;
                        result[item.id]=n;
                        left-=n;
                    }
                    foreach(var item in rest.OrderByDescending(x=>quota*x.weight%sum).ThenBy(x=>x.index).Take(left))
                        result[item.id]++;
                    break;
                }
                result[bound.id]=amount;
                rest.Remove(bound);
                left-=amount;
            }
            return result;
        }

        public static Dictionary<string,int> Counts(Plan p, string day)
        {
            if(!p.randomCount)
                return p.fixedTotal.HasValue ? Split(p,p.fixedTotal.Value,true) : new Dictionary<string,int>(p.counts);
            Validate(p);
            int target=p.minimum+(int)(Draw(p,day,"count")%(uint)(p.maximum-p.minimum+1));
            return Split(p,target,false);
        }
    }
}
