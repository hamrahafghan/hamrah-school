using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace HamrahSchool.Core.ValueObjects;

public static class ShiftNameCanonicalizerV1
{
    public const string AlgorithmVersion = "ShiftNameCanonicalizerV1";
    public const string UnicodeVersion = "15.1.0";

    private static readonly Unicode151Data Data = Unicode151Data.Load();

    public static string Normalize(string? name)
    {
        if (name is null)
            throw new ArgumentNullException(nameof(name));

        ValidateUtf16(name, nameof(name));

        var collapsed = CollapseWhitespace(name);
        if (collapsed.Length == 0)
            throw new ArgumentException(
                "نام شیفت پس از نرمال‌سازی نمی‌تواند خالی باشد.",
                nameof(name));

        var normalized = NormalizeNfc(collapsed.EnumerateRunes()
            .Select(rune => rune.Value));
        var folded = new List<int>(normalized.Count);

        foreach (var codePoint in normalized)
        {
            if (Data.CaseFolds.TryGetValue(codePoint, out var mapping))
                folded.AddRange(mapping);
            else
                folded.Add(codePoint);
        }

        return ToString(NormalizeNfc(folded));
    }

    internal static string NormalizeNfc(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateUtf16(value, nameof(value));
        return ToString(NormalizeNfc(value.EnumerateRunes()
            .Select(rune => rune.Value)));
    }

    private static void ValidateUtf16(string value, string parameterName)
    {
        for (var index = 0; index < value.Length; index++)
        {
            if (char.IsHighSurrogate(value[index]))
            {
                if (index + 1 >= value.Length ||
                    !char.IsLowSurrogate(value[index + 1]))
                {
                    throw new ArgumentException(
                        "متن باید شامل UTF-16 معتبر باشد.",
                        parameterName);
                }

                index++;
            }
            else if (char.IsLowSurrogate(value[index]))
            {
                throw new ArgumentException(
                    "متن باید شامل UTF-16 معتبر باشد.",
                    parameterName);
            }
        }
    }

    private static string CollapseWhitespace(string value)
    {
        var result = new StringBuilder(value.Length);
        var pendingSpace = false;

        foreach (var rune in value.EnumerateRunes())
        {
            if (IsUnicodeWhiteSpace(rune.Value))
            {
                if (result.Length > 0)
                    pendingSpace = true;

                continue;
            }

            if (pendingSpace)
                result.Append(' ');

            result.Append(rune.ToString());
            pendingSpace = false;
        }

        return result.ToString();
    }

    private static List<int> NormalizeNfc(IEnumerable<int> codePoints)
    {
        var decomposed = new List<int>();
        foreach (var codePoint in codePoints)
            Decompose(codePoint, decomposed);

        CanonicallyOrder(decomposed);
        return CanonicallyCompose(decomposed);
    }

    private static void Decompose(int codePoint, ICollection<int> output)
    {
        const int sBase = 0xAC00;
        const int lBase = 0x1100;
        const int vBase = 0x1161;
        const int tBase = 0x11A7;
        const int vCount = 21;
        const int tCount = 28;
        const int nCount = vCount * tCount;
        const int sCount = 19 * nCount;

        var syllableIndex = codePoint - sBase;
        if (syllableIndex is >= 0 and < sCount)
        {
            output.Add(lBase + syllableIndex / nCount);
            output.Add(vBase + syllableIndex % nCount / tCount);
            var trailingIndex = syllableIndex % tCount;
            if (trailingIndex != 0)
                output.Add(tBase + trailingIndex);
            return;
        }

        if (!Data.Decompositions.TryGetValue(codePoint, out var mapping))
        {
            output.Add(codePoint);
            return;
        }

        foreach (var component in mapping)
            Decompose(component, output);
    }

    private static void CanonicallyOrder(List<int> codePoints)
    {
        for (var index = 1; index < codePoints.Count; index++)
        {
            var combiningClass = GetCombiningClass(codePoints[index]);
            if (combiningClass == 0)
                continue;

            var insertionIndex = index;
            while (insertionIndex > 0)
            {
                var previousClass =
                    GetCombiningClass(codePoints[insertionIndex - 1]);
                if (previousClass == 0 || previousClass <= combiningClass)
                    break;

                (codePoints[insertionIndex - 1], codePoints[insertionIndex]) =
                    (codePoints[insertionIndex], codePoints[insertionIndex - 1]);
                insertionIndex--;
            }
        }
    }

    private static List<int> CanonicallyCompose(
        IReadOnlyList<int> codePoints)
    {
        var composed = new List<int>(codePoints.Count);
        var starterPosition = -1;
        var starter = 0;
        var lastCombiningClass = 0;

        foreach (var codePoint in codePoints)
        {
            var combiningClass = GetCombiningClass(codePoint);
            if (starterPosition >= 0 &&
                (lastCombiningClass < combiningClass ||
                 lastCombiningClass == 0) &&
                TryCompose(starter, codePoint, out var composite))
            {
                composed[starterPosition] = composite;
                starter = composite;
                continue;
            }

            if (combiningClass == 0)
            {
                starterPosition = composed.Count;
                starter = codePoint;
            }

            lastCombiningClass = combiningClass;
            composed.Add(codePoint);
        }

        return composed;
    }

    private static bool TryCompose(
        int first,
        int second,
        out int composite)
    {
        const int sBase = 0xAC00;
        const int lBase = 0x1100;
        const int vBase = 0x1161;
        const int tBase = 0x11A7;
        const int lCount = 19;
        const int vCount = 21;
        const int tCount = 28;
        const int nCount = vCount * tCount;
        const int sCount = lCount * nCount;

        if (first is >= lBase and < lBase + lCount &&
            second is >= vBase and < vBase + vCount)
        {
            composite =
                sBase + ((first - lBase) * vCount + second - vBase) * tCount;
            return true;
        }

        var syllableIndex = first - sBase;
        if (syllableIndex is >= 0 and < sCount &&
            syllableIndex % tCount == 0 &&
            second is > tBase and < tBase + tCount)
        {
            composite = first + second - tBase;
            return true;
        }

        return Data.Compositions.TryGetValue(
            CompositionKey(first, second),
            out composite);
    }

    private static int GetCombiningClass(int codePoint) =>
        Data.CombiningClasses.GetValueOrDefault(codePoint);

    private static long CompositionKey(int first, int second) =>
        ((long)first << 21) | (uint)second;

    private static string ToString(IEnumerable<int> codePoints)
    {
        var result = new StringBuilder();
        foreach (var codePoint in codePoints)
            result.Append(new Rune(codePoint).ToString());
        return result.ToString();
    }

    private static bool IsUnicodeWhiteSpace(int value)
    {
        return value is >= 0x0009 and <= 0x000D
            or 0x0020
            or 0x0085
            or 0x00A0
            or 0x1680
            or >= 0x2000 and <= 0x200A
            or 0x2028
            or 0x2029
            or 0x202F
            or 0x205F
            or 0x3000;
    }

    private sealed class Unicode151Data
    {
        private const string ResourceName =
            "HamrahSchool.Core.ValueObjects.Unicode151CanonicalData.txt";
        private const string ExpectedSha256 =
            "e0ab1d4ff9a931491a7874b54294dd2d1c56a2b1c050d93bd01554e3bd4f19fc";
        private const int ExpectedDecompositionCount = 2061;
        private const int ExpectedCombiningClassCount = 922;
        private const int ExpectedCaseFoldCount = 514;
        private const int ExpectedCompositionCount = 941;

        public Dictionary<int, int[]> Decompositions { get; } = [];
        public Dictionary<int, int> CombiningClasses { get; } = [];
        public Dictionary<int, int[]> CaseFolds { get; } = [];
        public Dictionary<long, int> Compositions { get; } = [];

        public static Unicode151Data Load()
        {
            using var stream = typeof(ShiftNameCanonicalizerV1)
                .Assembly.GetManifestResourceStream(ResourceName)
                ?? throw new InvalidOperationException(
                    $"Missing Unicode {UnicodeVersion} canonicalization data.");
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            var contents = buffer.ToArray();
            var actualSha256 = Convert.ToHexString(
                    SHA256.HashData(contents))
                .ToLowerInvariant();
            if (!StringComparer.Ordinal.Equals(
                    actualSha256,
                    ExpectedSha256))
            {
                throw new InvalidOperationException(
                    $"Unicode {UnicodeVersion} canonicalization data checksum mismatch: " +
                    $"expected {ExpectedSha256}, found {actualSha256}.");
            }

            using var reader = new StringReader(
                new UTF8Encoding(false, true).GetString(contents));

            var data = new Unicode151Data();
            var firstLine = true;
            while (reader.ReadLine() is { } line)
            {
                if (firstLine)
                {
                    firstLine = false;
                    if (!line.Contains(UnicodeVersion, StringComparison.Ordinal))
                        throw new InvalidOperationException(
                            "The Unicode canonicalization data version is invalid.");
                }

                if (line.Length == 0 || line[0] == '#')
                    continue;

                var fields = line.Split(';');
                switch (fields[0])
                {
                    case "D" when fields.Length == 3:
                        data.Decompositions.Add(
                            ParseHex(fields[1]),
                            ParseSequence(fields[2]));
                        break;
                    case "C" when fields.Length == 3:
                        data.CombiningClasses.Add(
                            ParseHex(fields[1]),
                            int.Parse(fields[2], CultureInfo.InvariantCulture));
                        break;
                    case "F" when fields.Length == 3:
                        data.CaseFolds.Add(
                            ParseHex(fields[1]),
                            ParseSequence(fields[2]));
                        break;
                    case "P" when fields.Length == 4:
                        data.Compositions.Add(
                            CompositionKey(
                                ParseHex(fields[1]),
                                ParseHex(fields[2])),
                            ParseHex(fields[3]));
                        break;
                    default:
                        throw new InvalidOperationException(
                            "The Unicode canonicalization data is malformed.");
                }
            }

            if (firstLine)
                throw new InvalidOperationException(
                    "The Unicode canonicalization data is empty.");

            if (data.Decompositions.Count != ExpectedDecompositionCount ||
                data.CombiningClasses.Count != ExpectedCombiningClassCount ||
                data.CaseFolds.Count != ExpectedCaseFoldCount ||
                data.Compositions.Count != ExpectedCompositionCount)
            {
                throw new InvalidOperationException(
                    $"Unicode {UnicodeVersion} canonicalization data record counts are invalid: " +
                    $"D={data.Decompositions.Count}, C={data.CombiningClasses.Count}, " +
                    $"F={data.CaseFolds.Count}, P={data.Compositions.Count}.");
            }

            return data;
        }

        private static int ParseHex(string value) =>
            int.Parse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

        private static int[] ParseSequence(string value) =>
            value.Split(',').Select(ParseHex).ToArray();
    }
}
