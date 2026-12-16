using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace NuciCraft.API.ArchitectureTests
{
    [TestFixture]
    public sealed class MappingConventionTests
    {
        private static readonly string[] MappingMethodNames =
        [
            "ToDataObject", "ToDataObjects", "ToDomainModel", "ToDomainModels", "ToServiceModel", "ToServiceModels"
        ];

        public static IEnumerable<TestCaseData> MappingFiles
            => SourceProject.Files().Where(testCase =>
                testCase.Arguments[0] is SourceProject { Name: "NuciCraft.API" } project &&
                testCase.Arguments[1] is SyntaxTree tree &&
                tree.FilePath.Contains("Service/Mapping", StringComparison.Ordinal));

        [Test]
        public void GivenTheProductionSources_WhenCheckingMappingFiles_ThenAtLeastOneMappingExtensionExists()
        {
            string[] mappingFiles = [.. SourceProject.All
                .Where(project => string.Equals(project.Name, "NuciCraft.API", StringComparison.Ordinal))
                .SelectMany(project => project.Trees)
                .Select(tree => tree.FilePath)
                .Where(path => path.Contains("Service/Mapping", StringComparison.Ordinal))];

            Assert.That(mappingFiles, Is.Not.Empty, "Mapping extensions must exist for the selected rule to be meaningful.");
        }

        [TestCaseSource(nameof(MappingFiles))]
        public void GivenAMappingFile_WhenCheckingTheType_ThenItIsAnInternalStaticMappingExtensionsClass(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (ClassDeclarationSyntax declaration in tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                if (!declaration.Identifier.ValueText.EndsWith("MappingExtensions", StringComparison.Ordinal))
                {
                    violations.Add($"{SourceProject.Location(declaration)}: Mapping classes are named NounMappingExtensions.");
                }

                if (!declaration.Modifiers.Any(token => token.Text == "static"))
                {
                    violations.Add($"{SourceProject.Location(declaration)}: Mapping classes are static.");
                }

                if (!declaration.Modifiers.Any(token => token.Text == "internal"))
                {
                    violations.Add($"{SourceProject.Location(declaration)}: Mapping classes are internal.");
                }

                if (string.Equals(declaration.Identifier.ValueText, "HomeMappingExtensions", StringComparison.Ordinal))
                {
                    continue;
                }

                BaseNamespaceDeclarationSyntax? namespaceDeclaration = declaration.Ancestors()
                    .OfType<BaseNamespaceDeclarationSyntax>()
                    .FirstOrDefault();

                if (namespaceDeclaration is not null &&
                    !namespaceDeclaration.Name.ToString().EndsWith(".Mapping", StringComparison.Ordinal))
                {
                    violations.Add($"{SourceProject.Location(declaration)}: Mapping extensions use the singular .Mapping namespace.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(MappingFiles))]
        public void GivenAMappingMethod_WhenCheckingItsSignature_ThenItIsAnInternalStaticExtensionWithAPrescribedName(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (MethodDeclarationSyntax method in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (method.Modifiers.Any(token => token.Text == "private"))
                {
                    continue;
                }

                if (!method.Modifiers.Any(token => token.Text == "static"))
                {
                    violations.Add($"{SourceProject.Location(method)}: Mapping methods are static.");
                }

                if (!method.Modifiers.Any(token => token.Text == "internal"))
                {
                    violations.Add($"{SourceProject.Location(method)}: Mapping methods are internal.");
                }

                if (!MappingMethodNames.Contains(method.Identifier.ValueText, StringComparer.Ordinal))
                {
                    violations.Add($"{SourceProject.Location(method)}: Mapping methods use ToServiceModel(s) or ToDataObject(s).");
                }

                if (method.ParameterList.Parameters.Count < 1 ||
                    !method.ParameterList.Parameters[0].Modifiers.Any(token => token.Text == "this"))
                {
                    violations.Add($"{SourceProject.Location(method)}: Mapping methods are extension methods.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(MappingFiles))]
        public void GivenAMappingMethod_WhenCheckingItsBody_ThenSingleInitialisersUseExpressionBodies(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (MethodDeclarationSyntax method in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (method.ExpressionBody is not null)
                {
                    continue;
                }

                if (method.Body is null)
                {
                    continue;
                }

                if (method.Body.Statements.Count == 1 &&
                    method.Body.Statements[0] is ReturnStatementSyntax)
                {
                    violations.Add($"{SourceProject.Location(method)}: Use an expression body for single-return mapping methods.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }
    }
}
