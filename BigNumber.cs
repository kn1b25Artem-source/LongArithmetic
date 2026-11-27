namespace LongArithmetic;

/// <summary>
/// Ціле число довільної довжини, подане масивом десяткових цифр і знаком.
/// Молодший розряд зберігається в елементі з індексом 0, тому цифра на позиції i
/// має вагу 10^i. Об'єкти незмінні: жодна операція не змінює свої аргументи.
/// </summary>
public sealed class BigNumber : IComparable<BigNumber>
{
    /// <summary>Найбільша довжина числа (у цифрах), яку дозволено вводити.</summary>
    public const int MaxInputDigits = 10_000;

    // Нормалізований масив: старша цифра ненульова.
    // Єдиний виняток - число 0, яке подається масивом { 0 }.
    private readonly int[] _digits;

    /// <summary>Число 0.</summary>
    public static readonly BigNumber Zero = new(new[] { 0 }, false);

    private BigNumber(int[] normalizedDigits, bool negative)
    {
        _digits = normalizedDigits;
        bool isZero = normalizedDigits.Length == 1 && normalizedDigits[0] == 0;
        IsNegative = negative && !isZero;           // «мінус нуль» не існує
    }

    /// <summary>Чи від'ємне число.</summary>
    public bool IsNegative { get; }

    /// <summary>Кількість десяткових цифр у модулі числа.</summary>
    public int Length => _digits.Length;

    /// <summary>Чи дорівнює число нулю.</summary>
    public bool IsZero => _digits.Length == 1 && _digits[0] == 0;

    // ------------------------------------------------------------------
    //  Створення та виведення
    // ------------------------------------------------------------------

    /// <summary>
    /// Розбирає рядок виду [+|-]цифри. Ведучі нулі відкидаються.
    /// Повертає false і текст помилки, якщо рядок некоректний
    /// або число має більше maxDigits значущих цифр.
    /// </summary>
    public static bool TryParse(string? text, int maxDigits, out BigNumber result, out string error)
    {
        result = Zero;
        error = "";

        string s = (text ?? "").Trim();
        if (s.Length == 0)
        {
            error = "порожній рядок";
            return false;
        }

        int pos = 0;
        bool negative = false;
        if (s[0] == '+' || s[0] == '-')
        {
            negative = s[0] == '-';
            pos = 1;
            if (s.Length == 1)
            {
                error = "після знака немає цифр";
                return false;
            }
        }

        // Дозволені лише символи '0'..'9' (не char.IsDigit: він пропустив би й «інші» цифри Unicode).
        for (int i = pos; i < s.Length; i++)
        {
            if (s[i] < '0' || s[i] > '9')
            {
                error = $"недопустимий символ '{s[i]}' на позиції {i + 1}";
                return false;
            }
        }

        // Пропускаємо ведучі нулі, але залишаємо хоча б одну цифру.
        int first = pos;
        while (first < s.Length - 1 && s[first] == '0') first++;

        int length = s.Length - first;
        if (length > maxDigits)
        {
            error = $"число містить {length} {UaText.Digits(length)}, а дозволено не більше {maxDigits}";
            return false;
        }

        // Рядок читається зліва направо (старша цифра першою), а масив заповнюється
        // від молодшого розряду: останній символ рядка стає елементом [0].
        var digits = new int[length];
        for (int i = 0; i < length; i++)
            digits[i] = s[s.Length - 1 - i] - '0';

        result = new BigNumber(digits, negative);
        return true;
    }

    /// <summary>Те саме з обмеженням MaxInputDigits.</summary>
    public static bool TryParse(string? text, out BigNumber result, out string error)
        => TryParse(text, MaxInputDigits, out result, out error);

    /// <summary>Розбирає рядок; при помилці кидає FormatException.</summary>
    public static BigNumber Parse(string text)
    {
        if (!TryParse(text, out BigNumber value, out string error))
            throw new FormatException("Некоректне число: " + error + ".");
        return value;
    }

    /// <summary>Випадкове число рівно з length цифр (старша цифра від 1 до 9).</summary>
    public static BigNumber GenerateRandom(Random rng, int length, bool negative = false)
    {
        ArgumentNullException.ThrowIfNull(rng);
        if (length < 1) throw new ArgumentOutOfRangeException(nameof(length));

        var digits = new int[length];
        for (int i = 0; i < length - 1; i++)
            digits[i] = rng.Next(10);
        digits[length - 1] = rng.Next(1, 10);
        return new BigNumber(digits, negative);
    }

    /// <summary>Десятковий запис числа (зі знаком «-» для від'ємних).</summary>
    public override string ToString()
    {
        int n = _digits.Length;
        int offset = IsNegative ? 1 : 0;
        var chars = new char[n + offset];
        if (IsNegative) chars[0] = '-';
        for (int i = 0; i < n; i++)
            chars[offset + i] = (char)('0' + _digits[n - 1 - i]);   // старша цифра - першою
        return new string(chars);
    }

    // ------------------------------------------------------------------
    //  Порівняння
    // ------------------------------------------------------------------

    /// <summary>Порівняння з урахуванням знака: -1, 0 або 1.</summary>
    public int CompareTo(BigNumber? other)
    {
        if (other is null) return 1;
        if (IsNegative != other.IsNegative) return IsNegative ? -1 : 1;
        int byModulus = CompareMagnitudes(_digits, other._digits);
        return IsNegative ? -byModulus : byModulus;
    }

    // Порівняння модулів: спершу довжини, потім цифри від старшого розряду.
    private static int CompareMagnitudes(int[] a, int[] b)
    {
        if (a.Length != b.Length) return a.Length < b.Length ? -1 : 1;
        for (int i = a.Length - 1; i >= 0; i--)
        {
            if (a[i] != b[i]) return a[i] < b[i] ? -1 : 1;
        }
        return 0;
    }

    // ------------------------------------------------------------------
    //  Арифметика зі знаком
    // ------------------------------------------------------------------

    public static BigNumber operator +(BigNumber a, BigNumber b) => Add(a, b);
    public static BigNumber operator -(BigNumber a, BigNumber b) => Subtract(a, b);
    public static BigNumber operator *(BigNumber a, BigNumber b) => Multiply(a, b);
    public static BigNumber operator -(BigNumber a) => Negate(a);

    /// <summary>Число з протилежним знаком (масив цифр спільний, бо об'єкти незмінні).</summary>
    public static BigNumber Negate(BigNumber a)
    {
        ArgumentNullException.ThrowIfNull(a);
        return new BigNumber(a._digits, !a.IsNegative);
    }

    /// <summary>Сума a + b.</summary>
    public static BigNumber Add(BigNumber a, BigNumber b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);

        // Однакові знаки: додаємо модулі, знак зберігається.
        if (a.IsNegative == b.IsNegative)
            return new BigNumber(AddMagnitudes(a._digits, b._digits), a.IsNegative);

        // Різні знаки: від більшого модуля віднімаємо менший, знак - як у більшого.
        int cmp = CompareMagnitudes(a._digits, b._digits);
        if (cmp == 0) return Zero;
        return cmp > 0
            ? new BigNumber(SubtractMagnitudes(a._digits, b._digits), a.IsNegative)
            : new BigNumber(SubtractMagnitudes(b._digits, a._digits), b.IsNegative);
    }

    /// <summary>Різниця a - b, зведена до додавання: a + (-b).</summary>
    public static BigNumber Subtract(BigNumber a, BigNumber b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return Add(a, Negate(b));
    }

    /// <summary>Добуток a * b. Знак - «мінус», якщо знаки множників різні.</summary>
    public static BigNumber Multiply(BigNumber a, BigNumber b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (a.IsZero || b.IsZero) return Zero;
        return new BigNumber(MultiplyMagnitudes(a._digits, b._digits), a.IsNegative != b.IsNegative);
    }

    /// <summary>
    /// Множення «стовпчиком» із перенесенням у внутрішньому циклі.
    /// Потрібне лише для порівняння швидкодії з основним варіантом (див. Benchmark).
    /// </summary>
    internal static BigNumber MultiplyClassic(BigNumber a, BigNumber b)
    {
        if (a.IsZero || b.IsZero) return Zero;
        return new BigNumber(MultiplyMagnitudesClassic(a._digits, b._digits), a.IsNegative != b.IsNegative);
    }

    // ------------------------------------------------------------------
    //  Операції над модулями (масивами цифр без знака)
    // ------------------------------------------------------------------

    // Додавання «стовпчиком»: цифра = (a[i] + b[i] + перенос) mod 10, новий перенос - 0 або 1.
    // Складність O(max(n, m)).
    private static int[] AddMagnitudes(int[] a, int[] b)
    {
        int[] longer = a.Length >= b.Length ? a : b;
        int[] shorter = a.Length >= b.Length ? b : a;

        var result = new int[longer.Length];
        int carry = 0;
        for (int i = 0; i < longer.Length; i++)
        {
            int sum = longer[i] + (i < shorter.Length ? shorter[i] : 0) + carry;
            if (sum >= 10)
            {
                result[i] = sum - 10;
                carry = 1;
            }
            else
            {
                result[i] = sum;
                carry = 0;
            }
        }

        if (carry == 0) return result;

        // Лишився перенос зі старшого розряду: у числа з'являється ще одна цифра.
        Array.Resize(ref result, longer.Length + 1);
        result[longer.Length] = 1;
        return result;
    }

    // Віднімання «стовпчиком» для |larger| >= |smaller|: якщо цифри не вистачає, «позичаємо» 10.
    // Складність O(n).
    private static int[] SubtractMagnitudes(int[] larger, int[] smaller)
    {
        var result = new int[larger.Length];
        int borrow = 0;
        for (int i = 0; i < larger.Length; i++)
        {
            int diff = larger[i] - borrow - (i < smaller.Length ? smaller[i] : 0);
            if (diff < 0)
            {
                diff += 10;
                borrow = 1;
            }
            else
            {
                borrow = 0;
            }
            result[i] = diff;
        }

        // Тут borrow == 0, бо larger >= smaller. Старші розряди могли обнулитися.
        return TrimLeadingZeros(result);
    }

    // Множення «стовпчиком» з відкладеним перенесенням.
    // Добуток цифр a[i] * b[j] додається до комірки acc[i + j] (її вага 10^(i+j)),
    // а переноси виконуються один раз наприкінці. Складність O(n * m).
    private static int[] MultiplyMagnitudes(int[] a, int[] b)
    {
        int n = a.Length, m = b.Length;

        // Захист від переповнення int: у комірці накопичується не більше min(n, m) добутків
        // по <= 81, а разом із переносом - не більше 90 * min(n, m).
        // Для n, m <= 10 000 це не більше 900 000, тобто великий запас.
        if ((long)Math.Min(n, m) * 90 > int.MaxValue)
            throw new OverflowException("Множники занадто довгі для int-накопичувачів.");

        var acc = new int[n + m];
        for (int i = 0; i < n; i++)
        {
            int ai = a[i];
            for (int j = 0; j < m; j++)
                acc[i + j] += ai * b[j];
        }

        // Єдиний прохід нормалізації: лишаємо в комірці цифру, решту переносимо далі.
        int carry = 0;
        for (int k = 0; k < acc.Length; k++)
        {
            int current = acc[k] + carry;
            acc[k] = current % 10;
            carry = current / 10;
        }
        // carry == 0: добуток n- та m-цифрових чисел має не більше n + m цифр.

        return TrimLeadingZeros(acc);
    }

    // Класичний варіант: перенос обчислюється одразу в кожному кроці внутрішнього циклу
    // (тобто ділення й остача виконуються n * m разів, а не n + m).
    private static int[] MultiplyMagnitudesClassic(int[] a, int[] b)
    {
        int n = a.Length, m = b.Length;
        var result = new int[n + m];
        for (int i = 0; i < n; i++)
        {
            int carry = 0;
            int ai = a[i];
            for (int j = 0; j < m; j++)
            {
                int current = result[i + j] + ai * b[j] + carry;
                result[i + j] = current % 10;
                carry = current / 10;
            }
            result[i + m] = carry;      // цю комірку попередні рядки ще не зачіпали
        }
        return TrimLeadingZeros(result);
    }

    // Відкидає старші нулі (з кінця масиву), залишаючи щонайменше одну цифру.
    private static int[] TrimLeadingZeros(int[] digits)
    {
        int n = digits.Length;
        while (n > 1 && digits[n - 1] == 0) n--;
        if (n == digits.Length) return digits;

        var trimmed = new int[n];
        Array.Copy(digits, trimmed, n);
        return trimmed;
    }
}
