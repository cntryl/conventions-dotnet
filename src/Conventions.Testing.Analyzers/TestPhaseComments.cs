using System;
using System.Buffers;
using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Cntryl.Conventions.Testing.Analyzers;

/// <summary>
/// Locates the Arrange/Act/Assert phase markers inside a test body.
/// </summary>
public static class TestPhaseComments
{
    static readonly IReadOnlyList<string> AllMissing = Array.AsReadOnly(
        new[] { "is missing '// Arrange', '// Act', '// Assert'" });

    static readonly string[] MissingMessages =
    [
        "",
        "is missing '// Arrange'",
        "is missing '// Act'",
        "is missing '// Arrange', '// Act'",
        "is missing '// Assert'",
        "is missing '// Arrange', '// Assert'",
        "is missing '// Act', '// Assert'",
        "is missing '// Arrange', '// Act', '// Assert'",
    ];
    static readonly IReadOnlyList<string>?[] CachedViolations = new IReadOnlyList<string>?[1 << 5];
    const string ActBeforeArrange = "declares '// Act' before '// Arrange'";
    const string AssertBeforeAct = "declares '// Assert' before '// Act'";

    /// <summary>The comment that opens the arrange phase.</summary>
    public const string Arrange = "// Arrange";

    /// <summary>The comment that opens the act phase.</summary>
    public const string Act = "// Act";

    /// <summary>The comment that opens the assert phase.</summary>
    public const string Assert = "// Assert";

    /// <summary>
    /// Returns the source position of each phase marker in <paramref name="body"/>, or -1 when absent.
    /// A marker may carry trailing prose, so <c>// Arrange: two subscribers</c> counts as arrange.
    /// </summary>
    public static (int ArrangeAt, int ActAt, int AssertAt) Locate(BlockSyntax body) =>
        Scan(body, CancellationToken.None);

    /// <inheritdoc cref="Locate(BlockSyntax)"/>
    internal static (int ArrangeAt, int ActAt, int AssertAt) Scan(BlockSyntax body, CancellationToken cancellationToken)
    {
        if (body is null)
        {
            throw new ArgumentNullException(nameof(body));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var markers = (ArrangeAt: -1, ActAt: -1, AssertAt: -1);
        // Small methods are cheaper to search as text. Confirm every candidate against Roslyn
        // so strings, disabled code, and other trivia cannot masquerade as phase comments.
        var span = body.Span;
        var triviaSpan = span;
        var text = body.SyntaxTree.GetText(cancellationToken);
        if (span.Length <= 4096)
        {
            var buffer = ArrayPool<char>.Shared.Rent(span.Length);
            try
            {
                text.CopyTo(span.Start, buffer, 0, span.Length);
                var start = 0;
                while (true)
                {
                    var index = buffer.AsSpan(start, span.Length - start).IndexOf("// A".AsSpan());
                    if (index < 0)
                    {
                        return markers;
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    var position = span.Start + start + index;
                    var trivia = body.FindTrivia(position);
                    if (trivia.SpanStart != position || !trivia.IsKind(SyntaxKind.SingleLineCommentTrivia))
                    {
                        // One literal or disabled block can contain many apparent markers.
                        // Let Roslyn skip it as a unit instead of resolving each match.
                        triviaSpan = TextSpan.FromBounds(position, span.End);
                        break;
                    }

                    if (RecordMarker(trivia, text, ref markers))
                    {
                        return markers;
                    }

                    start = trivia.Span.End - span.Start;
                }
            }
            finally
            {
                ArrayPool<char>.Shared.Return(buffer);
            }
        }
        else if (TryScanChunkedText(body, text, span, cancellationToken, ref markers, out triviaSpan))
        {
            return markers;
        }

        // A large literal contributes only a single token to the syntax walk.
        foreach (var trivia in body.DescendantTrivia(triviaSpan))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) && RecordMarker(trivia, text, ref markers))
            {
                break;
            }
        }

        return markers;
    }

    static bool TryScanChunkedText(
        BlockSyntax body,
        SourceText text,
        TextSpan span,
        CancellationToken cancellationToken,
        ref (int ArrangeAt, int ActAt, int AssertAt) markers,
        out TextSpan fallbackSpan)
    {
        const int chunkLength = 4096;
        const int candidateLength = 4;
        var buffer = ArrayPool<char>.Shared.Rent(chunkLength + candidateLength - 1);
        try
        {
            var chunkStart = span.Start;
            while (chunkStart < span.End)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var currentChunkLength = Math.Min(chunkLength, span.End - chunkStart);
                var copyLength = Math.Min(
                    currentChunkLength + candidateLength - 1,
                    span.End - chunkStart);
                text.CopyTo(chunkStart, buffer, 0, copyLength);

                var offset = 0;
                var nextChunkStart = chunkStart + currentChunkLength;
                while (offset < currentChunkLength)
                {
                    var searchLength = Math.Min(
                        copyLength - offset,
                        currentChunkLength - offset + candidateLength - 1);
                    var index = buffer.AsSpan(offset, searchLength).IndexOf("// A".AsSpan());
                    if (index < 0)
                    {
                        break;
                    }

                    offset += index;
                    cancellationToken.ThrowIfCancellationRequested();
                    var position = chunkStart + offset;
                    var trivia = body.FindTrivia(position);
                    if (trivia.SpanStart != position || !trivia.IsKind(SyntaxKind.SingleLineCommentTrivia))
                    {
                        fallbackSpan = TextSpan.FromBounds(position, span.End);
                        return false;
                    }

                    if (RecordMarker(trivia, text, ref markers))
                    {
                        fallbackSpan = default;
                        return true;
                    }

                    var triviaEndOffset = trivia.Span.End - chunkStart;
                    if (triviaEndOffset > currentChunkLength)
                    {
                        nextChunkStart = trivia.Span.End;
                        break;
                    }

                    offset = triviaEndOffset;
                }

                chunkStart = nextChunkStart;
            }

            fallbackSpan = default;
            return true;
        }
        finally
        {
            ArrayPool<char>.Shared.Return(buffer);
        }
    }

    static bool RecordMarker(
        SyntaxTrivia trivia,
        SourceText text,
        ref (int ArrangeAt, int ActAt, int AssertAt) markers)
    {
        if (markers.ArrangeAt < 0 && Matches(text, trivia.Span, Arrange))
        {
            markers.ArrangeAt = trivia.SpanStart;
        }
        else if (markers.ActAt < 0 && Matches(text, trivia.Span, Act))
        {
            markers.ActAt = trivia.SpanStart;
        }
        else if (markers.AssertAt < 0 && Matches(text, trivia.Span, Assert))
        {
            markers.AssertAt = trivia.SpanStart;
        }

        return markers.ArrangeAt >= 0 && markers.ActAt >= 0 && markers.AssertAt >= 0;
    }

    /// <summary>
    /// Describes every way the located markers depart from an ordered Arrange/Act/Assert body.
    /// An empty list means the body conforms.
    /// </summary>
    public static IReadOnlyList<string> Violations(int arrangeAt, int actAt, int assertAt)
    {
        if (arrangeAt >= 0 && arrangeAt <= actAt && actAt <= assertAt)
        {
            return Array.Empty<string>();
        }

        if (arrangeAt < 0 && actAt < 0 && assertAt < 0)
        {
            return AllMissing;
        }

        var missingMask = (arrangeAt < 0 ? 1 : 0)
            | (actAt < 0 ? 2 : 0)
            | (assertAt < 0 ? 4 : 0);
        var actBeforeArrange = arrangeAt >= 0 && actAt >= 0 && actAt < arrangeAt;
        var assertBeforeAct = actAt >= 0 && assertAt >= 0 && assertAt < actAt;
        return GetViolations(missingMask, actBeforeArrange, assertBeforeAct);
    }

    static IReadOnlyList<string> GetViolations(
        int missingMask,
        bool actBeforeArrange,
        bool assertBeforeAct)
    {
        var key = missingMask
            | (actBeforeArrange ? 1 << 3 : 0)
            | (assertBeforeAct ? 1 << 4 : 0);
        if (key == 0)
        {
            return Array.Empty<string>();
        }

        var cached = Volatile.Read(ref CachedViolations[key]);
        if (cached is not null)
        {
            return cached;
        }

        var count = (missingMask == 0 ? 0 : 1)
            + (actBeforeArrange ? 1 : 0)
            + (assertBeforeAct ? 1 : 0);
        var problems = new string[count];
        var index = 0;
        if (missingMask != 0)
        {
            problems[index++] = MissingMessages[missingMask];
        }

        if (actBeforeArrange)
        {
            problems[index++] = ActBeforeArrange;
        }

        if (assertBeforeAct)
        {
            problems[index] = AssertBeforeAct;
        }

        IReadOnlyList<string> result = Array.AsReadOnly(problems);
        return Interlocked.CompareExchange(ref CachedViolations[key], result, null) ?? result;
    }

    static bool Matches(SourceText text, TextSpan span, string marker)
    {
        if (span.Length < marker.Length)
        {
            return false;
        }

        for (var index = 0; index < marker.Length; index++)
        {
            if (text[span.Start + index] != marker[index])
            {
                return false;
            }
        }

        if (span.Length == marker.Length)
        {
            return true;
        }

        var next = text[span.Start + marker.Length];
        return !char.IsLetterOrDigit(next);
    }
}
