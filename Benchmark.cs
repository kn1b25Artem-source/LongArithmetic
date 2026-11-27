using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

namespace LongArithmetic;

/// <summary>
/// Експериментальна оцінка швидкодії: час додавання, віднімання та множення
/// для чисел різної довжини і перевірка теоретичної складності (O(n) та O(n^2)).
/// </summary>
internal static class Benchmark
{
    // Зберігаємо результат, щоб компілятор не відкинув «зайві» обчислення.
    private static object? _sink;

    private static readonly int[] Sizes = { 100, 500, 1000, 2500, 5000, 10_000 };

    public static void Run(TextWriter output, string? csvPath)
    {
        output.WriteLine("=== ВИМІРЮВАННЯ ШВИДКОДІЇ ===");
        output.WriteLine($"Середовище: {RuntimeInformation.OSDescription}; .NET {Environment.Version}; " +
                         $"логічних процесорів: {Environment.ProcessorCount}");
#if DEBUG
        output.WriteLine("УВАГА: це Debug-збірка, час буде завищеним. Для вимірювань: dotnet run -c Release -- bench");
#endif
        output.WriteLine("Операнди: випадкові n-цифрові числа (фіксоване зерно). Значення - середній час однієї операції.");
        output.WriteLine();

        int count = Sizes.Length;
        var addUs = new double[count];          // додавання, мкс
        var subUs = new double[count];          // віднімання, мкс
        var mulMs = new double[count];          // множення (відкладений перенос), мс
        var mulClassicMs = new double[count];   // множення (перенос у циклі), мс
        var referenceUs = new double[count];    // System.Numerics.BigInteger, мкс

        WarmUp();

        for (int k = 0; k < count; k++)
        {
            int n = Sizes[k];
            var rng = new Random(1000 + n);
            BigNumber a = BigNumber.GenerateRandom(rng, n);
            BigNumber b = BigNumber.GenerateRandom(rng, n);
            BigInteger x = BigInteger.Parse(a.ToString());
            BigInteger y = BigInteger.Parse(b.ToString());

            addUs[k] = MeasureMicroseconds(() => a + b);
            subUs[k] = MeasureMicroseconds(() => a - b);
            mulMs[k] = MeasureMicroseconds(() => a * b) / 1000.0;
            mulClassicMs[k] = MeasureMicroseconds(() => BigNumber.MultiplyClassic(a, b)) / 1000.0;
            referenceUs[k] = MeasureMicroseconds(() => x * y);
            output.WriteLine($"  виміряно n = {n}");
        }

        // ---- таблиця ----
        output.WriteLine();
        output.WriteLine(Row("n, цифр", "додавання, мкс", "віднімання, мкс", "множення, мс", "множення (клас.), мс", "BigInteger *, мкс"));
        for (int k = 0; k < count; k++)
        {
            output.WriteLine(Row(Sizes[k].ToString(), F(addUs[k]), F(subUs[k]), F(mulMs[k]), F(mulClassicMs[k]), F(referenceUs[k])));
        }
        output.WriteLine("  множення       - відкладений перенос (основний алгоритм програми)");
        output.WriteLine("  множення (клас.) - перенос обчислюється в кожному кроці внутрішнього циклу");

        // ---- висновки з вимірювань ----
        int from = Array.IndexOf(Sizes, 1000);
        output.WriteLine();
        output.WriteLine("Показник степеня k у залежності t ~ n^k (за точками n >= 1000):");
        output.WriteLine($"  додавання                 k = {Exponent(Sizes, addUs, from):F2}   (теорія: 1)");
        output.WriteLine($"  віднімання                k = {Exponent(Sizes, subUs, from):F2}   (теорія: 1)");
        output.WriteLine($"  множення                  k = {Exponent(Sizes, mulMs, from):F2}   (теорія: 2)");
        output.WriteLine($"  множення (клас.)          k = {Exponent(Sizes, mulClassicMs, from):F2}   (теорія: 2)");

        int last = count - 1;
        output.WriteLine();
        output.WriteLine($"Відкладений перенос швидший за класичний у {mulClassicMs[last] / mulMs[last]:F1} раза (n = {Sizes[last]}).");
        output.WriteLine($"BigInteger швидший за нашу реалізацію множення приблизно у {mulMs[last] * 1000.0 / referenceUs[last]:F0} разів (n = {Sizes[last]}).");
        output.WriteLine($"Зростання часу при подвоєнні n ({Sizes[last - 1]} -> {Sizes[last]}): " +
                         $"додавання x{addUs[last] / addUs[last - 1]:F1}, віднімання x{subUs[last] / subUs[last - 1]:F1}, " +
                         $"множення x{mulMs[last] / mulMs[last - 1]:F1}.");

        if (!string.IsNullOrWhiteSpace(csvPath))
        {
            var csv = new StringBuilder();
            csv.AppendLine("n;add_us;sub_us;mul_ms;mul_classic_ms;biginteger_mul_us");
            for (int k = 0; k < count; k++)
                csv.AppendLine(string.Join(';', Sizes[k], F(addUs[k]), F(subUs[k]), F(mulMs[k]), F(mulClassicMs[k]), F(referenceUs[k])));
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

    // Середній час однієї операції в мікросекундах.
    // Швидкі операції виконуються пакетами, щоб накладні витрати таймера не спотворювали результат.
    private static double MeasureMicroseconds(Func<object> operation)
    {
        _sink = operation();
        long probeStart = Stopwatch.GetTimestamp();
        _sink = operation();
        double single = Seconds(probeStart);
        int batch = single <= 0 ? 1000 : (int)Math.Clamp(0.02 / single, 1, 1_000_000);    // пакет ~ 20 мс

        long runs = 0;
        double total = 0;
        while (total < 0.3 || runs < 3)
        {
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < batch; i++)
                _sink = operation();
            total += Seconds(start);
            runs += batch;
        }
        return total / runs * 1e6;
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

    private static string Row(string c1, string c2, string c3, string c4, string c5, string c6) =>
        $"{c1,8} | {c2,15} | {c3,15} | {c4,13} | {c5,20} | {c6,18}";
}
