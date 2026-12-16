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
    public sealed class SecurityBoundaryAdditionTests
    {
        public static IEnumerable<TestCaseData> ProductionFiles
            => SourceProject.Files().Where(testCase => testCase.Arguments[0] is SourceProject { Name: "NuciCraft.API" });

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenAProductionType_WhenCheckingInheritance_ThenPublicTypesDoNotExposeObjectConstructorsOnly(
            object sourceProject,
            object sourceTree)
        {
            SourceProject project = (SourceProject)sourceProject;
            SyntaxTree tree = (SyntaxTree)sourceTree;
            SemanticModel model = project.Compilation.GetSemanticModel(tree);
            List<string> violations = [];

            foreach (ClassDeclarationSyntax declaration in tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                INamedTypeSymbol? symbol = model.GetDeclaredSymbol(declaration) as INamedTypeSymbol;

                if (symbol is null || symbol.DeclaredAccessibility is not Accessibility.Public)
                {
                    continue;
                }

                if (symbol.InstanceConstructors.Length > 0 && symbol.InstanceConstructors.All(constructor =>
                    constructor.DeclaredAccessibility is Accessibility.Private) &&
                    !symbol.AllInterfaces.Any(contract => contract.Name == "IEquatable") &&
                    !symbol.IsStatic &&
                    symbol.BaseType?.Name is not ("Operation" or "LogInfoKey"))
                {
                    violations.Add($"{SourceProject.Location(declaration)}: Public types expose constructors unless they are smart enumerations.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenAProductionSource_WhenCheckingRequiredImports_ThenNoGlobalImportsOrNullableDirectivesExist(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (DirectiveTriviaSyntax directive in tree.GetRoot().DescendantNodes(descendIntoTrivia: true)
                .OfType<DirectiveTriviaSyntax>())
            {
                if (directive is NullableDirectiveTriviaSyntax nullable && nullable.SettingToken.Text == "enable")
                {
                    violations.Add($"{SourceProject.Location(nullable)}: Enable nullable through project metadata, not directives.");
                }
            }

            foreach (UsingDirectiveSyntax usingDirective in tree.GetRoot().DescendantNodes().OfType<UsingDirectiveSyntax>())
            {
                if (usingDirective.GlobalKeyword.IsKind(SyntaxKind.GlobalKeyword))
                {
                    violations.Add($"{SourceProject.Location(usingDirective)}: Global using directives are forbidden.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenAProductionSource_WhenCheckingGeneratedSyntax_ThenItUsesNoPreviewFeatures(
            object sourceProject,
            object sourceTree)
        {
            SourceProject project = (SourceProject)sourceProject;
            SyntaxTree tree = (SyntaxTree)sourceTree;
            CSharpParseOptions options = (CSharpParseOptions)tree.Options;

            Assert.That(options.LanguageVersion, Is.Not.EqualTo(LanguageVersion.Preview), tree.FilePath);
            Assert.That(project.Compilation.LanguageVersion, Is.Not.EqualTo(LanguageVersion.Preview), tree.FilePath);
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenAProductionSource_WhenCheckingPublicConstants_ThenNoPublicConstantFieldsExist(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (FieldDeclarationSyntax field in tree.GetRoot().DescendantNodes().OfType<FieldDeclarationSyntax>())
            {
                bool isPublic = field.Modifiers.Any(token => token.Text == "public");
                bool isConstant = field.Modifiers.Any(token => token.Text == "const");

                if (isPublic && isConstant)
                {
                    violations.Add($"{SourceProject.Location(field)}: Expose public constant values as expression-bodied properties.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }
    }
}
