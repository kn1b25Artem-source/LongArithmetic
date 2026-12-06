using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

namespace LongArithmetic;

/// <summary>
/// Експериментальна оцінка швидкодії: час додавання, віднімання та множення
/// для чисел різної довжини (медіана та розкид min–max за серією повторів)
/// і перевірка теоретичної складності (O(n) та O(n^2)).
/// </summary>
internal static class Benchmark
{
    // Зберігаємо результат, щоб компілятор не відкинув «зайві» обчислення.
    private static object? _sink;

    // Кількість незалежних вимірювань для кожної довжини числа (для обчислення медіани та розкиду).
    private const int Trials = 7;

    private static readonly int[] Sizes = { 100, 500, 1000, 2500, 5000, 10_000 };

    private readonly record struct Stats(double Median, double Min, double Max);

    public static void Run(TextWriter output, string? csvPath)
    {
        output.WriteLine("=== ВИМІРЮВАННЯ ШВИДКОДІЇ ===");
        output.WriteLine($"Середовище: {RuntimeInformation.OSDescription}; .NET {Environment.Version}; " +
                         $"логічних процесорів: {Environment.ProcessorCount}");
#if DEBUG
        output.WriteLine("УВАГА: це Debug-збірка, час буде завищеним. Для вимірювань: dotnet run -c Release -- bench");
#endif
        output.WriteLine($"Операнди: випадкові n-цифрові числа (фіксоване зерно). Повторів на точку: {Trials} (медіана та min–max).");
        output.WriteLine();

        int count = Sizes.Length;
        var addStats = new Stats[count];          // додавання, мкс
        var subStats = new Stats[count];          // віднімання, мкс
        var mulStats = new Stats[count];          // множення (відкладений перенос), мс
        var mulClassicStats = new Stats[count];   // множення (перенос у циклі), мс
        var referenceStats = new Stats[count];    // System.Numerics.BigInteger, мкс

        WarmUp();

        for (int k = 0; k < count; k++)
        {
            int n = Sizes[k];
            var rng = new Random(1000 + n);
            BigNumber a = BigNumber.GenerateRandom(rng, n);
            BigNumber b = BigNumber.GenerateRandom(rng, n);
            BigInteger x = BigInteger.Parse(a.ToString());
            BigInteger y = BigInteger.Parse(b.ToString());

            var addSamples = new double[Trials];
            var subSamples = new double[Trials];
            var mulSamples = new double[Trials];
            var mulClassicSamples = new double[Trials];
            var refSamples = new double[Trials];

            for (int t = 0; t < Trials; t++)
            {
                addSamples[t] = MeasureMicroseconds(() => a + b);
                subSamples[t] = MeasureMicroseconds(() => a - b);
                mulSamples[t] = MeasureMicroseconds(() => a * b) / 1000.0;
                mulClassicSamples[t] = MeasureMicroseconds(() => BigNumber.MultiplyClassic(a, b)) / 1000.0;
                refSamples[t] = MeasureMicroseconds(() => x * y);
            }

            addStats[k] = ComputeStats(addSamples);
            subStats[k] = ComputeStats(subSamples);
            mulStats[k] = ComputeStats(mulSamples);
            mulClassicStats[k] = ComputeStats(mulClassicSamples);
            referenceStats[k] = ComputeStats(refSamples);

            output.WriteLine($"  виміряно n = {n} ({Trials} повторів)");
        }

        // ---- таблиця медіан ----
        output.WriteLine();
        output.WriteLine($"Медіанний час виконання однієї операції (за {Trials} повторами):");
        output.WriteLine(Row("n, цифр", "додавання, мкс", "віднімання, мкс", "множення, мс", "множення (клас.), мс", "BigInteger *, мкс"));
        for (int k = 0; k < count; k++)
        {
            output.WriteLine(Row(
                Sizes[k].ToString(),
                F(addStats[k].Median),
                F(subStats[k].Median),
                F(mulStats[k].Median),
                F(mulClassicStats[k].Median),
                F(referenceStats[k].Median)));
        }
        output.WriteLine("  множення         - відкладений перенос (основний алгоритм програми)");
        output.WriteLine("  множення (клас.) - перенос обчислюється в кожному кроці внутрішнього циклу");

        // ---- таблиця розкиду min–max ----
        output.WriteLine();
        output.WriteLine($"Розкид результатів [min .. max] за {Trials} повторами:");
        output.WriteLine(RowSpread("n, цифр", "додавання, мкс", "віднімання, мкс", "множення, мс", "множення (клас.), мс", "BigInteger *, мкс"));
        for (int k = 0; k < count; k++)
        {
            output.WriteLine(RowSpread(
                Sizes[k].ToString(),
                Range(addStats[k]),
                Range(subStats[k]),
                Range(mulStats[k]),
                Range(mulClassicStats[k]),
                Range(referenceStats[k])));
        }

        // ---- висновки з вимірювань (за медіанами) ----
        double[] addMed = addStats.Select(s => s.Median).ToArray();
        double[] subMed = subStats.Select(s => s.Median).ToArray();
        double[] mulMed = mulStats.Select(s => s.Median).ToArray();
        double[] mulClassicMed = mulClassicStats.Select(s => s.Median).ToArray();
        double[] refMed = referenceStats.Select(s => s.Median).ToArray();

        int from = Array.IndexOf(Sizes, 1000);
        output.WriteLine();
        output.WriteLine("Показник степеня k у залежності t ~ n^k (за медіанами, точки n >= 1000):");
        output.WriteLine($"  додавання                 k = {Exponent(Sizes, addMed, from):F2}   (теорія: 1)");
        output.WriteLine($"  віднімання                k = {Exponent(Sizes, subMed, from):F2}   (теорія: 1)");
        output.WriteLine($"  множення                  k = {Exponent(Sizes, mulMed, from):F2}   (теорія: 2)");
        output.WriteLine($"  множення (клас.)          k = {Exponent(Sizes, mulClassicMed, from):F2}   (теорія: 2)");

        int last = count - 1;
        output.WriteLine();
        output.WriteLine($"Відкладений перенос швидший за класичний у {mulClassicMed[last] / mulMed[last]:F1} раза (n = {Sizes[last]}).");
        output.WriteLine($"BigInteger швидший за нашу реалізацію множення приблизно у {mulMed[last] * 1000.0 / refMed[last]:F0} разів (n = {Sizes[last]}).");
        output.WriteLine($"Зростання медіанного часу при подвоєнні n ({Sizes[last - 1]} -> {Sizes[last]}): " +
                         $"додавання x{addMed[last] / addMed[last - 1]:F2}, віднімання x{subMed[last] / subMed[last - 1]:F2}, " +
                         $"множення x{mulMed[last] / mulMed[last - 1]:F2}.");

        if (!string.IsNullOrWhiteSpace(csvPath))
        {
            var csv = new StringBuilder();
            csv.AppendLine(string.Join(';',
                "n",
                "add_med_us", "add_min_us", "add_max_us",
                "sub_med_us", "sub_min_us", "sub_max_us",
                "mul_med_ms", "mul_min_ms", "mul_max_ms",
                "mul_classic_med_ms", "mul_classic_min_ms", "mul_classic_max_ms",
                "biginteger_mul_med_us", "biginteger_mul_min_us", "biginteger_mul_max_us"));

            for (int k = 0; k < count; k++)
            {
                csv.AppendLine(string.Join(';',
                    Sizes[k],
                    F(addStats[k].Median), F(addStats[k].Min), F(addStats[k].Max),
                    F(subStats[k].Median), F(subStats[k].Min), F(subStats[k].Max),
                    F(mulStats[k].Median), F(mulStats[k].Min), F(mulStats[k].Max),
                    F(mulClassicStats[k].Median), F(mulClassicStats[k].Min), F(mulClassicStats[k].Max),
                    F(referenceStats[k].Median), F(referenceStats[k].Min), F(referenceStats[k].Max)));
            }

            File.WriteAllText(csvPath, csv.ToString(), Encoding.UTF8);
            output.WriteLine();
            output.WriteLine($"Таблицю збережено у файл {csvPath}");
        }
    }

    // ------------------------------------------------------------------
    // Розігрів: щоб у вимірювання не потрапив час JIT-компіляції. Кілька раундів із паузами
    // дають середовищу час завершити фонову оптимізацію методів.
    private static void WarmUp()
    {
        var rng = new Random(1);
        BigNumber a = BigNumber.GenerateRandom(rng, 300);
        BigNumber b = BigNumber.GenerateRandom(rng, 300);
        BigInteger x = BigInteger.Parse(a.ToString());
        BigInteger y = BigInteger.Parse(b.ToString());

        for (int round = 0; round < 3; round++)
        {
            for (int i = 0; i < 3000; i++)
            {
                _sink = a + b;
                _sink = a - b;
                _sink = a * b;
                _sink = BigNumber.MultiplyClassic(a, b);
                _sink = x * y;
            }
            Thread.Sleep(150);
        }
    }

    // Середній час однієї операції в мікросекундах за один серійний прогін.
    // Швидкі операції виконуються пакетами, щоб накладні витрати таймера не спотворювали результат.
    private static double MeasureMicroseconds(Func<object> operation)
    {
        _sink = operation();
        long probeStart = Stopwatch.GetTimestamp();
        _sink = operation();
        double single = Seconds(probeStart);

        int batch = single <= 0 ? 1000 : (int)Math.Clamp(0.015 / single, 1, 1_000_000);   // пакет ~ 15 мс
        long runs = 0;
        double total = 0;

        while (total < 0.15 || runs < 3)
        {
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < batch; i++)
                _sink = operation();
            total += Seconds(start);
            runs += batch;
        }

        return total / runs * 1e6;
    }

    private static Stats ComputeStats(double[] samples)
    {
        var sorted = (double[])samples.Clone();
        Array.Sort(sorted);
        int mid = sorted.Length / 2;
        double median = sorted.Length % 2 == 1
            ? sorted[mid]
            : 0.5 * (sorted[mid - 1] + sorted[mid]);
        return new Stats(median, sorted[0], sorted[^1]);
    }

    private static double Seconds(long startTimestamp) =>
        (Stopwatch.GetTimestamp() - startTimestamp) / (double)Stopwatch.Frequency;

    // Нахил прямої log t = k * log n + c (метод найменших квадратів) для точок з номера from.
    private static double Exponent(int[] n, double[] t, int from)
    {
        int m = n.Length - from;
        double sx = 0, sy = 0, sxx = 0, sxy = 0;
        for (int i = from; i < n.Length; i++)
        {
            double x = Math.Log(n[i]);
            double y = Math.Log(t[i]);
            sx += x;
            sy += y;
            sxx += x * x;
            sxy += x * y;
        }
        return (m * sxy - sx * sy) / (m * sxx - sx * sx);
    }

    private static string F(double value) =>
        value < 10 ? value.ToString("F3", CultureInfo.CurrentCulture) : value.ToString("F1", CultureInfo.CurrentCulture);

    private static string Range(Stats s) => $"{F(s.Min)}..{F(s.Max)}";

    private static string Row(string c1, string c2, string c3, string c4, string c5, string c6) =>
        $"{c1,8} | {c2,15} | {c3,15} | {c4,13} | {c5,20} | {c6,18}";

    private static string RowSpread(string c1, string c2, string c3, string c4, string c5, string c6) =>
        $"{c1,8} | {c2,18} | {c3,18} | {c4,16} | {c5,21} | {c6,18}";
}
