using System.Diagnostics;
using System.Numerics;
using System.Text;

namespace LongArithmetic;

internal static class Program
{
    // Довші результати на екрані скорочуються (повний запис можна зберегти у файл).
    private const int PreviewLimit = 120;

    private static readonly Random Rng = new();

    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;

        // Режими без меню: dotnet run -c Release -- test | bench [файл.csv]
        if (args.Length > 0)
        {
            switch (args[0].ToLowerInvariant())
            {
                case "test":
                    return SelfTests.Run(Console.Out);
                case "bench":
                    Benchmark.Run(Console.Out, args.Length > 1 ? args[1] : null);
                    return 0;
                default:
                    Console.WriteLine("Невідома команда. Доступно: test, bench [файл.csv]");
                    return 1;
            }
        }

        RunMenu();
        return 0;
    }

    private static void RunMenu()
    {
        while (true)
        {
            Console.WriteLine();
            Console.WriteLine("=== Арифметика довгих цілих чисел (до 10 000 цифр) ===");
            Console.WriteLine("1 - Додавання");
            Console.WriteLine("2 - Віднімання");
            Console.WriteLine("3 - Множення");
            Console.WriteLine("4 - Самоперевірка (тести)");
            Console.WriteLine("5 - Вимірювання швидкодії");
            Console.WriteLine("0 - Вихід");
            Console.Write("Ваш вибір: ");

            string? choice = Console.ReadLine();
            if (choice is null) return;                 // кінець введення

            switch (choice.Trim())
            {
                case "1": RunOperation("Додавання", '+', (a, b) => a + b, (x, y) => x + y); break;
                case "2": RunOperation("Віднімання", '-', (a, b) => a - b, (x, y) => x - y); break;
                case "3": RunOperation("Множення", '*', (a, b) => a * b, (x, y) => x * y); break;
                case "4": SelfTests.Run(Console.Out); break;
                case "5": Benchmark.Run(Console.Out, null); break;
                case "0": return;
                default: Console.WriteLine("Невідомий пункт меню."); break;
            }
        }
    }

    // Зчитує два числа, виконує операцію, вимірює час і звіряє результат з еталоном BigInteger.
    private static void RunOperation(
        string title,
        char symbol,
        Func<BigNumber, BigNumber, BigNumber> operation,
        Func<BigInteger, BigInteger, BigInteger> reference)
    {
        Console.WriteLine();
        Console.WriteLine($"--- {title} ---");

        BigNumber? a = ReadNumber("Перше число");
        if (a is null) return;
        BigNumber? b = ReadNumber("Друге число");
        if (b is null) return;

        var timer = Stopwatch.StartNew();
        BigNumber result = operation(a, b);
        timer.Stop();

        // Еталонна перевірка виконується поза вимірюванням часу.
        BigInteger expected = reference(BigInteger.Parse(a.ToString()), BigInteger.Parse(b.ToString()));
        string text = result.ToString();
        bool matches = text == expected.ToString();

        Console.WriteLine();
        Console.WriteLine($"Довжина a: {a.Length} {UaText.Digits(a.Length)}; довжина b: {b.Length} {UaText.Digits(b.Length)}");
        Console.WriteLine($"Результат (a {symbol} b): {Preview(text)}");
        Console.WriteLine($"Довжина результату: {result.Length} {UaText.Digits(result.Length)}");
        Console.WriteLine($"Час виконання: {timer.Elapsed.TotalMilliseconds:F3} мс");
        Console.WriteLine(matches
            ? "Перевірка за System.Numerics.BigInteger: збігається [OK]"
            : "Перевірка за System.Numerics.BigInteger: НЕ ЗБІГАЄТЬСЯ [ПОМИЛКА]");

        if (text.Length > PreviewLimit)
        {
            Console.Write("Зберегти повний результат у файл result.txt? (т/н): ");
            string? answer = Console.ReadLine();
            if (answer is not null && answer.Trim().ToLowerInvariant() is "т" or "так" or "y" or "yes")
            {
                File.WriteAllText("result.txt", text);
                Console.WriteLine($"Збережено: {Path.GetFullPath("result.txt")}");
            }
        }
    }

    // Запитує число, доки не буде введено коректне. Порожній рядок - повернення в меню.
    private static BigNumber? ReadNumber(string prompt)
    {
        while (true)
        {
            Console.Write($"{prompt} (число, або 'r N' - випадкове з N цифр; Enter - у меню): ");
            string? line = Console.ReadLine();
            if (line is null) return null;
            line = line.Trim();
            if (line.Length == 0) return null;

            if (line[0] == 'r' || line[0] == 'R')
            {
                if (int.TryParse(line.AsSpan(1).Trim(), out int digits) && digits >= 1 && digits <= BigNumber.MaxInputDigits)
                    return BigNumber.GenerateRandom(Rng, digits);

                Console.WriteLine($"Помилка: після 'r' потрібне ціле число від 1 до {BigNumber.MaxInputDigits}.");
                continue;
            }

            if (BigNumber.TryParse(line, out BigNumber value, out string error))
                return value;

            Console.WriteLine($"Помилка: {error}.");
        }
    }

    private static string Preview(string text) =>
        text.Length <= PreviewLimit
            ? text
            : $"{text[..40]} ... {text[^40..]}   (показано початок і кінець)";
}

/// <summary>Правильна форма слова «цифра» після числівника (1 цифра, 2 цифри, 5 цифр).</summary>
internal static class UaText
{
    public static string Digits(int count)
    {
        int lastTwo = count % 100;
        int last = count % 10;
        if (lastTwo is >= 11 and <= 14) return "цифр";
        if (last == 1) return "цифра";
        if (last is >= 2 and <= 4) return "цифри";
        return "цифр";
    }
}
