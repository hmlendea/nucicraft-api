using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace NuciCraft.API.ArchitectureTests
{
    [TestFixture]
    public sealed class EnumerationClassConventionTests
    {
        public static IEnumerable<TestCaseData> ProductionFiles
            => SourceProject.Files().Where(testCase => testCase.Arguments[0] is SourceProject { Name: "NuciCraft.API" });

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenASourceFile_WhenCheckingNamespaces_ThenEnumerationsAreNotPlacedInDedicatedNamespaces(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (BaseNamespaceDeclarationSyntax declaration in tree.GetRoot().DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>())
            {
                string namespaceName = declaration.Name.ToString();

                if (namespaceName.EndsWith(".Enumerations", StringComparison.Ordinal) ||
                    namespaceName.EndsWith(".Enums", StringComparison.Ordinal))
                {
                    violations.Add($"{SourceProject.Location(declaration)}: Colocate enumerations with their domain.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenAnEnumerationClass_WhenCheckingItsShape_ThenTheCanonicalContractIsComplete(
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

                if (symbol is null || !IsEnumerationClass(symbol))
                {
                    continue;
                }

                if (symbol.DeclaredAccessibility is not Accessibility.Public)
                {
                    violations.Add($"{SourceProject.Location(declaration)}: Enumeration classes are public.");
                }

                if (!symbol.AllInterfaces.Any(contract => contract.Name == "IEquatable"))
                {
                    violations.Add($"{SourceProject.Location(declaration)}: Implement IEquatable<T>.");
                }

                if (!HasMember(symbol, "GetValues"))
                {
                    violations.Add($"{SourceProject.Location(declaration)}: Provide GetValues().");
                }

                if (!HasMember(symbol, "FromString"))
                {
                    violations.Add($"{SourceProject.Location(declaration)}: Provide FromString(string).");
                }

                bool hasEqualityOperator = symbol.GetMembers().OfType<IMethodSymbol>()
                    .Any(method => method.Name == "op_Equality");
                bool hasInequalityOperator = symbol.GetMembers().OfType<IMethodSymbol>()
                    .Any(method => method.Name == "op_Inequality");
                bool hasImplicitStringConversion = symbol.GetMembers().OfType<IMethodSymbol>()
                    .Any(method => method.Name == "op_Implicit");

                if (!hasEqualityOperator || !hasInequalityOperator)
                {
                    violations.Add($"{SourceProject.Location(declaration)}: Provide == and != operator overloads.");
                }

                if (!hasImplicitStringConversion)
                {
                    violations.Add($"{SourceProject.Location(declaration)}: Provide an implicit string conversion.");
                }

                if (!symbol.InstanceConstructors.Any(constructor =>
                    constructor.DeclaredAccessibility is Accessibility.Private))
                {
                    violations.Add($"{SourceProject.Location(declaration)}: Use a private constructor.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenAnEnumerationClass_WhenCheckingItsValues_ThenExpressionBodiedPropertiesAreUsed(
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

                if (symbol is null || !IsEnumerationClass(symbol))
                {
                    continue;
                }

                foreach (PropertyDeclarationSyntax property in declaration.Members.OfType<PropertyDeclarationSyntax>())
                {
                    if (!property.Modifiers.Any(token => token.Text == "static"))
                    {
                        continue;
                    }

                    if (property.ExpressionBody is null)
                    {
                        violations.Add($"{SourceProject.Location(property)}: Enumeration values are expression-bodied properties.");
                    }
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        private static bool IsEnumerationClass(INamedTypeSymbol symbol)
            => symbol.GetMembers().OfType<IFieldSymbol>().Any(field =>
                field.IsStatic &&
                field.IsReadOnly &&
                field.Type.Name == "Dictionary" &&
                field.Name == "values");

        private static bool HasMember(INamedTypeSymbol symbol, string name)
            => symbol.GetMembers(name).OfType<IMethodSymbol>().Any();
    }
}
