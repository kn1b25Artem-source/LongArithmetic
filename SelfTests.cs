using System.Diagnostics;
using System.Numerics;
using System.Text;

namespace LongArithmetic;

/// <summary>
/// Самоперевірка: порівнює результати BigNumber із заздалегідь відомими відповідями,
/// з еталоном System.Numerics.BigInteger та з алгебраїчними властивостями операцій.
/// </summary>
internal static class SelfTests
{
    private sealed record Case(string A, string B, string Sum, string Diff, string Prod);

    // Відповіді в таблиці обчислено вручну; під час запуску вони ще й звіряються з BigInteger,
    // щоб помилка в самій таблиці не залишилась непоміченою.
    private static readonly Case[] FixedCases =
    {
        new("0", "0", "0", "0", "0"),
        new("0", "5", "5", "-5", "0"),
        new("5", "0", "5", "5", "0"),
        new("7", "-7", "0", "14", "-49"),
        new("999", "1", "1000", "998", "999"),
        new("1000", "1", "1001", "999", "1000"),
        new("1", "1000", "1001", "-999", "1000"),
        new("-123", "-877", "-1000", "754", "107871"),
        new("-5", "3", "-2", "-8", "-15"),
        new("5", "-3", "2", "8", "-15"),
        new("-5", "-3", "-8", "-2", "15"),
        new("123456789", "987654321", "1111111110", "-864197532", "121932631112635269"),
        new("4294967296", "4294967296", "8589934592", "0", "18446744073709551616"),
        new("9223372036854775807", "9223372036854775807", "18446744073709551614", "0",
            "85070591730234615847396907784232501249"),
        new(Nines(20), "1", Pow10(20), Nines(19) + "8", Nines(20)),
        new(Pow10(20), "1", Pow10(19) + "1", Nines(20), Pow10(20)),
        new(Pow10(20), Pow10(20), "2" + new string('0', 20), "0", Pow10(40)),
    };

    private static int _total;
    private static int _failed;
    private static readonly List<string> Failures = new();
    private static TextWriter _out = TextWriter.Null;

    /// <summary>Запускає всі групи тестів. Повертає 0, якщо помилок немає, інакше 1.</summary>
    public static int Run(TextWriter output)
    {
        _out = output;
        _total = 0;
        _failed = 0;
        Failures.Clear();
        var timer = Stopwatch.StartNew();

        _out.WriteLine("=== САМОПЕРЕВІРКА: додавання, віднімання, множення ===");
        RunGroup("1. Характерні випадки (відповіді відомі наперед)", FixedCasesTest);
        RunGroup("2. Введення: коректні та некоректні рядки", InputValidationTest);
        RunGroup("3. Межа в 10 000 цифр", LimitTest);
        RunGroup("4. Випадкові тести проти System.Numerics.BigInteger", RandomAgainstReferenceTest);
        RunGroup("5. Алгебраїчні властивості", PropertiesTest);
        RunGroup("6. Два варіанти множення дають однаковий результат", MultiplyVariantsTest);

        timer.Stop();
        _out.WriteLine();
        _out.WriteLine($"ПІДСУМОК: пройдено {_total - _failed} із {_total} перевірок, помилок: {_failed}. " +
                       $"Час: {timer.Elapsed.TotalSeconds:F1} с.");
        foreach (string failure in Failures)
            _out.WriteLine("  ПОМИЛКА: " + failure);

        return _failed == 0 ? 0 : 1;
    }

    // ------------------------------------------------------------------
    //  Групи тестів
    // ------------------------------------------------------------------

    private static void FixedCasesTest()
    {
        int number = 0;
        foreach (Case c in FixedCases)
        {
            number++;
            BigNumber a = BigNumber.Parse(c.A);
            BigNumber b = BigNumber.Parse(c.B);
            BigInteger x = BigInteger.Parse(c.A);
            BigInteger y = BigInteger.Parse(c.B);

            string sum = (a + b).ToString();
            string diff = (a - b).ToString();
            string prod = (a * b).ToString();

            bool okSum = sum == c.Sum;
            bool okDiff = diff == c.Diff;
            bool okProd = prod == c.Prod;
            bool tableOk = c.Sum == (x + y).ToString() && c.Diff == (x - y).ToString() && c.Prod == (x * y).ToString();

            string context = $"тест {number}: a = {Short(c.A)}, b = {Short(c.B)}";
            Check(okSum, "сума, " + context);
            Check(okDiff, "різниця, " + context);
            Check(okProd, "добуток, " + context);
            Check(tableOk, "відповіді в таблиці не збігаються з еталоном, " + context);

            _out.WriteLine($"  Тест {number}: a = {Short(c.A)}, b = {Short(c.B)}");
            _out.WriteLine($"     a + b = {Short(sum)}   [{Mark(okSum)}]");
            _out.WriteLine($"     a - b = {Short(diff)}   [{Mark(okDiff)}]");
            _out.WriteLine($"     a * b = {Short(prod)}   [{Mark(okProd)}]");
        }
    }

    private static void InputValidationTest()
    {
        string[] invalid =
        {
            "", " ", "-", "+", "12a3", "1 2", "--5", "+-5", "1.5", "1e5", "0x10", "- 5", "12\n3",
            "\u0663",   // арабсько-індійська цифра «3» - не належить до символів '0'..'9'
        };
        foreach (string text in invalid)
        {
            bool accepted = BigNumber.TryParse(text, out _, out _);
            Check(!accepted, $"некоректний рядок прийнято: \"{text.Replace("\n", "\\n")}\"");
        }
        Check(!BigNumber.TryParse(null, out _, out _), "null прийнято як число");

        (string Input, string Expected)[] valid =
        {
            ("0", "0"), ("-0", "0"), ("+0", "0"), ("000", "0"), ("+0012", "12"),
            ("-000345", "-345"), ("  42  ", "42"), ("-7", "-7"),
        };
        foreach ((string input, string expected) in valid)
        {
            bool ok = BigNumber.TryParse(input, out BigNumber value, out _);
            Check(ok && value.ToString() == expected, $"розбір \"{input}\": очікувалось {expected}");
        }

        // Довжина: 10 000 цифр можна, 10 001 - ні; ведучі нулі та знак у довжину не входять.
        string limit = new string('7', BigNumber.MaxInputDigits);
        string tooLong = new string('7', BigNumber.MaxInputDigits + 1);
        Check(BigNumber.TryParse(limit, out _, out _), "10 000 цифр має прийматися");
        Check(!BigNumber.TryParse(tooLong, out _, out _), "10 001 цифра має відхилятися");
        Check(BigNumber.TryParse("-" + limit, out _, out _), "-(10 000 цифр) має прийматися");
        Check(!BigNumber.TryParse("-" + tooLong, out _, out _), "-(10 001 цифра) має відхилятися");
        Check(BigNumber.TryParse(new string('0', 5000) + limit, out BigNumber padded, out _) && padded.Length == 10_000,
              "ведучі нулі не мають враховуватися в довжині");

        bool threw = false;
        try { BigNumber.Parse("abc"); }
        catch (FormatException) { threw = true; }
        Check(threw, "Parse(\"abc\") має кидати FormatException");
    }

    private static void LimitTest()
    {
        const int N = BigNumber.MaxInputDigits;
        BigNumber nines = BigNumber.Parse(Nines(N));         // 10^N - 1
        BigNumber pow = BigNumber.Parse(Pow10(N - 1));       // 10^(N-1), рівно N цифр
        BigNumber one = BigNumber.Parse("1");

        Check((nines + one).ToString() == Pow10(N), "99...9 + 1 = 10...0 (результат має N+1 цифр)");
        Check((pow - one).ToString() == Nines(N - 1), "10^(N-1) - 1 = 99...9 (ланцюг позик через усі розряди)");
        Check((one - pow).ToString() == "-" + Nines(N - 1), "1 - 10^(N-1) = -99...9");
        Check((nines - nines).IsZero, "a - a = 0 для N-цифрового числа");
        Check((nines * one).ToString() == nines.ToString(), "a * 1 = a");
        Check((pow * pow).ToString() == Pow10(2 * N - 2), "10^(N-1) * 10^(N-1) = 10^(2N-2)");

        // (10^N - 1)^2 = 10^(2N) - 2*10^N + 1  ->  "9...98" "0...01", разом 2N цифр
        BigNumber square = nines * nines;
        string expectedSquare = Nines(N - 1) + "8" + new string('0', N - 1) + "1";
        Check(square.ToString() == expectedSquare, "(10^N - 1)^2 = 99...9800...01");
        Check(square.Length == 2 * N, "добуток двох N-цифрових чисел може мати 2N цифр");

        _out.WriteLine($"  Найбільший добуток: {N} x {N} цифр -> {square.Length} цифр");
    }

    private static void RandomAgainstReferenceTest()
    {
        var rng = new Random(20260504);        // фіксоване зерно: тести відтворювані
        RunRandomPairs(rng, pairs: 3000, maxLength: 60);
        RunRandomPairs(rng, pairs: 400, maxLength: 1000);
        RunRandomPairs(rng, pairs: 30, maxLength: BigNumber.MaxInputDigits);
        _out.WriteLine("  Пари: 3000 (до 60 цифр), 400 (до 1000 цифр), 30 (до 10 000 цифр); знаки, нуль та ланцюги переносів/позик включені");
    }

    private static void RunRandomPairs(Random rng, int pairs, int maxLength)
    {
        for (int i = 0; i < pairs; i++)
        {
            BigNumber a = RandomNumber(rng, maxLength);
            BigNumber b = RandomNumber(rng, maxLength);
            string sa = a.ToString();
            string sb = b.ToString();
            BigInteger x = BigInteger.Parse(sa);
            BigInteger y = BigInteger.Parse(sb);
            string context = $", a = {Short(sa)}, b = {Short(sb)}";

            Check((a + b).ToString() == (x + y).ToString(), "сума" + context);
            Check((a - b).ToString() == (x - y).ToString(), "різниця" + context);
            Check((a * b).ToString() == (x * y).ToString(), "добуток" + context);
        }
    }

    private static void PropertiesTest()
    {
        var rng = new Random(777);
        for (int i = 0; i < 300; i++)
        {
            BigNumber a = RandomNumber(rng, 300);
            BigNumber b = RandomNumber(rng, 300);
            BigNumber c = RandomNumber(rng, 300);

            Check(Same(a + b, b + a), "комутативність додавання");
            Check(Same(a * b, b * a), "комутативність множення");
            Check(Same((a + b) + c, a + (b + c)), "асоціативність додавання");
            Check(Same((a * b) * c, a * (b * c)), "асоціативність множення");
            Check(Same(a * (b + c), a * b + a * c), "дистрибутивність");
            Check(Same((a + b) - b, a), "(a + b) - b = a");
            Check((a - a).IsZero, "a - a = 0");
            Check((a + (-a)).IsZero, "a + (-a) = 0");
            Check(Same(-(-a), a), "-(-a) = a");
            Check((a.CompareTo(b) < 0) == (b - a).CompareTo(BigNumber.Zero) > 0, "a < b  <=>  b - a > 0");
        }
    }

    private static void MultiplyVariantsTest()
    {
        var rng = new Random(4242);
        for (int i = 0; i < 300; i++)
        {
            BigNumber a = RandomNumber(rng, 2000);
            BigNumber b = RandomNumber(rng, 2000);
            Check(Same(a * b, BigNumber.MultiplyClassic(a, b)), "відкладений перенос і класичний варіант дають різні результати");
        }
    }

    // ------------------------------------------------------------------
    //  Допоміжні засоби
    // ------------------------------------------------------------------

    private static void RunGroup(string title, Action body)
    {
        _out.WriteLine();
        _out.WriteLine($"[{title}]");
        int total0 = _total;
        int failed0 = _failed;
        var timer = Stopwatch.StartNew();

        body();

        int total = _total - total0;
        int failed = _failed - failed0;
        _out.WriteLine($"  Результат групи: {total - failed} із {total} перевірок пройдено ({timer.ElapsedMilliseconds} мс)");
    }

    private static void Check(bool ok, string what)
    {
        _total++;
        if (ok) return;
        _failed++;
        if (Failures.Count < 25) Failures.Add(what);
    }

    private static bool Same(BigNumber x, BigNumber y) => x.CompareTo(y) == 0;

    private static string Mark(bool ok) => ok ? "OK" : "ПОМИЛКА";

    private static string Nines(int count) => new string('9', count);

    private static string Pow10(int exponent) => "1" + new string('0', exponent);

    // Скорочений запис довгого числа для виведення.
    private static string Short(string s) =>
        s.Length <= 44 ? s : $"{s[..18]}...({s.Length} симв.)...{s[^18..]}";

    // Випадкове число довжиною до maxLength цифр: кілька «патернів», щоб перевірити довгі ланцюги переносів і позик.
    private static BigNumber RandomNumber(Random rng, int maxLength)
    {
        if (rng.Next(30) == 0) return BigNumber.Zero;

        int length = rng.Next(5) == 0 ? maxLength : rng.Next(1, maxLength + 1);
        var text = new StringBuilder(length + 1);
        if (rng.Next(2) == 0) text.Append('-');

        switch (rng.Next(6))
        {
            case 0:     // самі дев'ятки: найдовші ланцюги переносу
                text.Append('9', length);
                break;
            case 1:     // одиниця й нулі: найдовші ланцюги позики
                text.Append('1').Append('0', length - 1);
                break;
            case 2:     // переважно нулі
                text.Append((char)('1' + rng.Next(9)));
                for (int i = 1; i < length; i++)
                    text.Append(rng.Next(10) == 0 ? (char)('0' + rng.Next(10)) : '0');
                break;
            default:    // випадкові цифри
                text.Append((char)('1' + rng.Next(9)));
                for (int i = 1; i < length; i++)
                    text.Append((char)('0' + rng.Next(10)));
                break;
        }
        return BigNumber.Parse(text.ToString());
    }
}
