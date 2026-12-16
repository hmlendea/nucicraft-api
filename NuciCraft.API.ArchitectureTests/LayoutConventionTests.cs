using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

using NUnit.Framework;

namespace NuciCraft.API.ArchitectureTests
{
    [TestFixture]
    public sealed class LayoutConventionTests
    {
        public static IEnumerable<TestCaseData> SourceFiles => SourceProject.Files();

        public static IEnumerable<TestCaseData> ProductionFiles
            => SourceProject.Files().Where(testCase => testCase.Arguments[0] is SourceProject { Name: "NuciCraft.API" });

        [TestCaseSource(nameof(SourceFiles))]
        public void GivenASourceFile_WhenCheckingLineEndings_ThenNoTrailingWhitespaceOrRepeatedBlankLinesExist(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            string text = tree.GetText().ToString().Replace("\r\n", "\n", StringComparison.Ordinal);
            string[] lines = text.Split('\n');
            List<string> violations = [];

            for (int lineIndex = 0; lineIndex < lines.Length; lineIndex += 1)
            {
                string line = lines[lineIndex];

                if (line.Length > 0 && char.IsWhiteSpace(line[^1]))
                {
                    violations.Add($"{tree.FilePath}:{lineIndex + 1}: Remove trailing whitespace.");
                }

                if (lineIndex > 1 && string.IsNullOrWhiteSpace(line) && string.IsNullOrWhiteSpace(lines[lineIndex - 1]))
                {
                    violations.Add($"{tree.FilePath}:{lineIndex + 1}: Use a single blank line, never consecutive blanks.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(SourceFiles))]
        public void GivenASourceFile_WhenCheckingUsings_ThenNoGlobalUsingAndOneBlankLineBeforeTheNamespace(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            CompilationUnitSyntax root = (CompilationUnitSyntax)tree.GetRoot();
            List<string> violations = [];

            if (root.Usings.Any(usingDirective => usingDirective.GlobalKeyword.IsKind(SyntaxKind.GlobalKeyword)))
            {
                violations.Add($"{tree.FilePath}: Global usings are forbidden; add the import to each file that needs it.");
            }

            string text = tree.GetText().ToString().Replace("\r\n", "\n", StringComparison.Ordinal);
            string[] lines = text.Split('\n');
            int namespaceIndex = Array.FindIndex(lines, line => line.StartsWith("namespace ", StringComparison.Ordinal));

            if (namespaceIndex > 1 && lines[namespaceIndex - 2].TrimEnd().EndsWith(';') &&
                !string.IsNullOrWhiteSpace(lines[namespaceIndex - 1]))
            {
                violations.Add($"{tree.FilePath}:{namespaceIndex + 1}: Separate the last using from the namespace with exactly one blank line.");
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(SourceFiles))]
        public void GivenASourceFile_WhenCheckingExpressionBodies_ThenTheArrowNeverEndsALine(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            SourceText text = tree.GetText();
            List<string> violations = [];

            foreach (ArrowExpressionClauseSyntax arrow in tree.GetRoot().DescendantNodes().OfType<ArrowExpressionClauseSyntax>())
            {
                if (arrow.Parent is not (MethodDeclarationSyntax or PropertyDeclarationSyntax))
                {
                    continue;
                }

                int lineIndex = arrow.ArrowToken.GetLocation().GetLineSpan().StartLinePosition.Line;
                TextLine line = text.Lines[lineIndex];
                int column = arrow.ArrowToken.Span.End - line.Start;

                if (column >= line.Span.Length)
                {
                    continue;
                }

                string remainder = line.ToString()[column..];

                if (string.IsNullOrWhiteSpace(remainder))
                {
                    violations.Add($"{SourceProject.Location(arrow)}: Never end a line with the expression-body arrow.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenASourceFile_WhenCheckingTypes_ThenFullyQualifiedNamesAreNotUsedInline(
            object sourceProject,
            object sourceTree)
        {
            SourceProject project = (SourceProject)sourceProject;
            SyntaxTree tree = (SyntaxTree)sourceTree;
            SemanticModel model = project.Compilation.GetSemanticModel(tree);
            List<string> violations = [];

            foreach (QualifiedNameSyntax qualified in tree.GetRoot().DescendantNodes().OfType<QualifiedNameSyntax>())
            {
                if (qualified.Ancestors().Any(ancestor =>
                    ancestor is UsingDirectiveSyntax or BaseNamespaceDeclarationSyntax))
                {
                    continue;
                }

                if (model.GetSymbolInfo(qualified).Symbol is not INamedTypeSymbol)
                {
                    continue;
                }

                violations.Add($"{SourceProject.Location(qualified)}: Import the namespace and use the short type name.");
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }
    }
}
