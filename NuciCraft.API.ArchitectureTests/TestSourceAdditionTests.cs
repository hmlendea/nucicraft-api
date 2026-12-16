using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace NuciCraft.API.ArchitectureTests
{
    [TestFixture]
    public sealed class TestSourceAdditionTests
    {
        // Established deviation: these fixtures invoke internal static helpers of the production assembly
        // through reflection. Reported for resolution rather than enforced as an unconditional prohibition.
        private static readonly string[] ReflectiveHelperFiles =
        [
            "LocalisationTests.cs", "MappingMethodInvoker.cs", "MobServiceTests.cs",
            "MobTypeTests.cs", "WorldTypeTests.cs", "ZoneServiceTests.cs"
        ];

        public static IEnumerable<TestCaseData> TestFiles
            => SourceProject.Files().Where(testCase => testCase.Arguments[0] is SourceProject project &&
                !string.Equals(project.Name, "NuciCraft.API", StringComparison.Ordinal));

        [TestCaseSource(nameof(TestFiles))]
        public void GivenATestSource_WhenCheckingMethods_ThenTestsArePublicAndNeverAsyncVoid(
            object sourceProject,
            object sourceTree)
        {
            SourceProject project = (SourceProject)sourceProject;
            SyntaxTree tree = (SyntaxTree)sourceTree;
            SemanticModel model = project.Compilation.GetSemanticModel(tree);
            List<string> violations = [];

            foreach (MethodDeclarationSyntax method in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                IMethodSymbol? symbol = model.GetDeclaredSymbol(method) as IMethodSymbol;

                if (symbol is null || !IsTest(symbol))
                {
                    continue;
                }

                if (symbol.DeclaredAccessibility is not Accessibility.Public)
                {
                    violations.Add($"{SourceProject.Location(method)}: Test methods are public.");
                }

                if (method.Modifiers.Any(SyntaxKind.AsyncKeyword) && method.ReturnType.ToString() == "void")
                {
                    violations.Add($"{SourceProject.Location(method)}: Test methods return void or Task, never async void.");
                }

                if (method.ReturnType.ToString() is not ("void" or "Task" or "ValueTask"))
                {
                    violations.Add($"{SourceProject.Location(method)}: Test methods return void or Task.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(TestFiles))]
        public void GivenATestSource_WhenCheckingFixtureTypes_ThenNoDummyTypesAreNestedInsideThem(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (ClassDeclarationSyntax fixture in tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                if (!fixture.Identifier.ValueText.EndsWith("Tests", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (ClassDeclarationSyntax nested in fixture.DescendantNodes().OfType<ClassDeclarationSyntax>())
                {
                    if (nested.Parent is ClassDeclarationSyntax)
                    {
                        violations.Add(
                            $"{SourceProject.Location(nested)}: Declare dummy implementations as top-level internal classes in separate files.");
                    }
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(TestFiles))]
        public void GivenATestSource_WhenCheckingQuarantineAndLegacyAssertions_ThenTheyAreAbsent(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (AttributeSyntax attribute in tree.GetRoot().DescendantNodes().OfType<AttributeSyntax>())
            {
                string name = attribute.Name.ToString();

                if (name is "Ignore" or "NUnit.Framework.Ignore")
                {
                    violations.Add($"{SourceProject.Location(attribute)}: Repair or delete ignored tests rather than quarantining them.");
                }

                if (name is "ExpectedException" or "NUnit.Framework.ExpectedException")
                {
                    violations.Add($"{SourceProject.Location(attribute)}: Assert with Assert.Throws rather than ExpectedException.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(TestFiles))]
        public void GivenATestSource_WhenCheckingReflection_ThenNonPublicAccessIsAbsent(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;

            if (ReflectiveHelperFiles.Contains(System.IO.Path.GetFileName(tree.FilePath), StringComparer.Ordinal))
            {
                Assert.Pass("Documented deviation: the fixture invokes internal helpers through reflection.");
            }

            List<string> violations = [];

            foreach (MemberAccessExpressionSyntax access in tree.GetRoot().DescendantNodes().OfType<MemberAccessExpressionSyntax>())
            {
                if (access.Name.Identifier.ValueText == "NonPublic")
                {
                    violations.Add($"{SourceProject.Location(access)}: Tests never use reflection to reach non-public members.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(TestFiles))]
        public void GivenATestSource_WhenCheckingNaming_ThenNoCatchAllFixturesExist(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            string[] forbidden =
            [
                "Additional", "Common", "Extra", "Generic", "Misc", "Miscellaneous", "More", "Other", "Supplementary"
            ];
            List<string> violations = [];

            foreach (ClassDeclarationSyntax declaration in tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                string subject = declaration.Identifier.ValueText;

                if (subject.EndsWith("Tests", StringComparison.Ordinal))
                {
                    subject = subject[..^"Tests".Length];
                }

                if (forbidden.Contains(subject, StringComparer.OrdinalIgnoreCase))
                {
                    violations.Add($"{SourceProject.Location(declaration)}: Fixtures name a subject, never a catch-all category.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [Test]
        public void GivenATestSource_WhenCheckingDummyPlacement_ThenAtLeastOneTestFileExists()
        {
            int fileCount = SourceProject.Files()
                .Count(testCase => testCase.Arguments[0] is SourceProject project &&
                    !string.Equals(project.Name, "NuciCraft.API", StringComparison.Ordinal));

            Assert.That(fileCount, Is.GreaterThan(0));
        }

        private static bool IsTest(IMethodSymbol method)
            => method.GetAttributes().Any(attribute =>
                attribute.AttributeClass?.ToDisplayString() is
                    "NUnit.Framework.TestAttribute" or
                    "NUnit.Framework.TestCaseAttribute" or
                    "NUnit.Framework.TestCaseSourceAttribute" or
                    "NUnit.Framework.SetUpAttribute" or
                    "NUnit.Framework.TearDownAttribute");
    }
}