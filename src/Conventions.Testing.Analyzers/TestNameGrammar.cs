using System;
using System.Collections.Generic;
using System.Threading;

namespace Cntryl.Conventions.Testing.Analyzers;

/// <summary>
/// Parses PascalCase test names into their Should/Given/When clauses.
/// </summary>
public static class TestNameGrammar
{
    static readonly string[] ViolationMessages =
    [
        "must start with 'Should'",
        "must state an outcome after 'Should'",
        "must state a precondition with 'Given<State>'",
        "must state a trigger with 'When<Action>'",
        "must state an outcome between 'Should' and 'Given'",
        "must state an outcome between 'Should' and 'When'",
        "must order clauses as Should, then Given, then When",
        "must state a precondition after 'Given'",
        "must state an action after 'When'",
    ];
    static readonly IReadOnlyList<string>?[] CachedViolations = new IReadOnlyList<string>?[1 << ViolationMessages.Length];
    static readonly IReadOnlyList<string> MissingNameViolation =
        Array.AsReadOnly(new[] { "must be named Should<Outcome>" });

    /// <summary>The required prefix that states the expected outcome.</summary>
    public const string ShouldPrefix = TestVerbInflection.ShouldPrefix;

    /// <summary>The clause keyword that introduces the precondition.</summary>
    public const string GivenKeyword = "Given";

    /// <summary>The clause keyword that introduces the triggering action.</summary>
    public const string WhenKeyword = "When";

    /// <summary>
    /// Finds <paramref name="word"/> where it starts a PascalCase word inside <paramref name="name"/>,
    /// so <c>Given</c> matches <c>ShouldXGivenY</c> but not <c>ShouldForgivenessApply</c>.
    /// </summary>
    public static int IndexOfWord(string name, string word)
    {
        if (string.IsNullOrEmpty(name) || word is null)
        {
            return -1;
        }

        var index = name.IndexOf(word, 1, StringComparison.Ordinal);
        while (index >= 0)
        {
            var end = index + word.Length;
            if (end == name.Length || char.IsUpper(name[end]) || char.IsDigit(name[end]))
            {
                return index;
            }

            index = name.IndexOf(word, index + 1, StringComparison.Ordinal);
        }

        return -1;
    }

    /// <summary>
    /// Describes every way <paramref name="name"/> departs from the configured grammar.
    /// An empty list means the name conforms.
    /// </summary>
    public static IReadOnlyList<string> Violations(string name, bool requireGiven, bool requireWhen)
    {
        if (string.IsNullOrEmpty(name))
        {
            return MissingNameViolation;
        }

        var problemMask = 0;
        var hasShould = name.StartsWith(ShouldPrefix, StringComparison.Ordinal);
        if (!hasShould)
        {
            problemMask |= 1 << 0;
        }
        else if (name.Length == ShouldPrefix.Length)
        {
            problemMask |= 1 << 1;
        }

        var givenIndex = IndexOfWord(name, GivenKeyword);
        var whenIndex = IndexOfWord(name, WhenKeyword);

        if (requireGiven && givenIndex < 0)
        {
            problemMask |= 1 << 2;
        }

        if (requireWhen && whenIndex < 0)
        {
            problemMask |= 1 << 3;
        }

        if (hasShould && givenIndex == ShouldPrefix.Length)
        {
            problemMask |= 1 << 4;
        }
        else if (hasShould && whenIndex == ShouldPrefix.Length)
        {
            problemMask |= 1 << 5;
        }

        if (givenIndex >= 0 && whenIndex >= 0 && whenIndex < givenIndex)
        {
            problemMask |= 1 << 6;
        }

        if (givenIndex >= 0 && (givenIndex + GivenKeyword.Length == name.Length || givenIndex + GivenKeyword.Length == whenIndex))
        {
            problemMask |= 1 << 7;
        }

        if (whenIndex >= 0 && (whenIndex + WhenKeyword.Length == name.Length || whenIndex + WhenKeyword.Length == givenIndex))
        {
            problemMask |= 1 << 8;
        }

        return GetViolations(problemMask);
    }

    static IReadOnlyList<string> GetViolations(int problemMask)
    {
        if (problemMask == 0)
        {
            return Array.Empty<string>();
        }

        var cached = Volatile.Read(ref CachedViolations[problemMask]);
        if (cached is not null)
        {
            return cached;
        }

        var count = 0;
        for (var index = 0; index < ViolationMessages.Length; index++)
        {
            if ((problemMask & (1 << index)) != 0)
            {
                count++;
            }
        }

        var messages = new string[count];
        var messageIndex = 0;
        for (var index = 0; index < ViolationMessages.Length; index++)
        {
            if ((problemMask & (1 << index)) != 0)
            {
                messages[messageIndex++] = ViolationMessages[index];
            }
        }

        IReadOnlyList<string> result = Array.AsReadOnly(messages);
        return Interlocked.CompareExchange(ref CachedViolations[problemMask], result, null) ?? result;
    }

    /// <summary>
    /// Derives a <c>Should</c>-prefixed replacement for a third-person test name such as
    /// <c>AcceptsValidRoute</c>, or <see langword="null"/> when no safe rewrite exists.
    /// </summary>
    public static string? TryDeriveShouldName(string name) => TestVerbInflection.TryDeriveShouldName(name);
}
