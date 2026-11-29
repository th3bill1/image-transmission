using ImageTransmission.Core.Coding;
using Xunit.Sdk;

namespace ImageTransmission.Core.Tests.TestSupport;

/// <summary>
/// Finds codec implementations in ImageTransmission.Core by their <see cref="IErrorCorrectingCode.Id"/>,
/// so the tests do not depend on concrete class names and compile before the codecs exist.
/// </summary>
internal static class Codecs
{
    public static IErrorCorrectingCode Get(string id)
    {
        var candidates = typeof(IErrorCorrectingCode).Assembly
            .GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false }
                && typeof(IErrorCorrectingCode).IsAssignableFrom(type)
                && type.GetConstructor(Type.EmptyTypes) is not null)
            .Select(type => (IErrorCorrectingCode)Activator.CreateInstance(type)!)
            .Where(codec => codec.Id == id)
            .ToArray();

        return candidates.Length switch
        {
            1 => candidates[0],
            0 => throw new XunitException(
                $"No IErrorCorrectingCode with Id '{id}' and a parameterless constructor exists in ImageTransmission.Core yet."),
            _ => throw new XunitException(
                $"More than one IErrorCorrectingCode has Id '{id}'.")
        };
    }

    /// <summary>All combinations of <paramref name="size"/> distinct indexes from 0..n-1.</summary>
    public static IEnumerable<int[]> Combinations(int n, int size, int start = 0)
    {
        if (size == 0)
        {
            yield return [];
            yield break;
        }

        for (var i = start; i <= n - size; i++)
        {
            foreach (var rest in Combinations(n, size - 1, i + 1))
            {
                yield return [i, .. rest];
            }
        }
    }

    /// <summary>Every 4-bit message combined with every error pattern of the given weight.</summary>
    public static TheoryData<int, int[]> MessagesWithErrors(int codewordLength, int errorCount)
    {
        var data = new TheoryData<int, int[]>();
        for (var message = 0; message < 16; message++)
        {
            foreach (var positions in Combinations(codewordLength, errorCount))
            {
                data.Add(message, positions);
            }
        }

        return data;
    }
}
