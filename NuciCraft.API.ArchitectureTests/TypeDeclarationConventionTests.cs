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
    public sealed class TypeDeclarationConventionTests
    {
        private static readonly string[] InterfaceCreationExemptNamespaces =
        [
            "Controllers", "DataObjects", "Models", "Requests", "Responses"
        ];

        public static IEnumerable<TestCaseData> ProductionFiles
            => SourceProject.Files().Where(testCase => testCase.Arguments[0] is SourceProject { Name: "NuciCraft.API" });

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenAType_WhenCheckingSealing_ThenInheritanceCapableClassesAreSealed(
            object sourceProject,
            object sourceTree)
        {
            SourceProject project = (SourceProject)sourceProject;
            SyntaxTree tree = (SyntaxTree)sourceTree;
            SemanticModel model = project.Compilation.GetSemanticModel(tree);
            HashSet<INamedTypeSymbol> derivedFrom = CollectDerivedBaseTypes(project);
            List<string> violations = [];

            foreach (ClassDeclarationSyntax declaration in tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                INamedTypeSymbol? symbol = model.GetDeclaredSymbol(declaration) as INamedTypeSymbol;

                if (symbol is null || symbol.IsAbstract || symbol.IsStatic)
                {
                    continue;
                }

                if (declaration.Modifiers.Any(SyntaxKind.SealedKeyword))
                {
                    continue;
                }

                if (derivedFrom.Contains(symbol, SymbolEqualityComparer.Default))
                {
                    continue;
                }

                violations.Add($"{SourceProject.Location(declaration)}: Seal classes that are not designed for inheritance.");
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenAServiceClass_WhenCheckingContracts_ThenAnInterfaceContractIsImplemented(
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

                if (symbol is null || symbol.IsStatic || symbol.IsAbstract)
                {
                    continue;
                }

                string namespaceName = symbol.ContainingNamespace.ToDisplayString();

                if (!HasExemptInterfaceRole(namespaceName))
                {
                    continue;
                }

                bool hasPublicInstanceMethod = symbol.GetMembers().OfType<IMethodSymbol>()
                    .Any(method => method.DeclaredAccessibility is Accessibility.Public &&
                        method.MethodKind is MethodKind.Ordinary &&
                        !method.IsStatic);

                if (!hasPublicInstanceMethod)
                {
                    continue;
                }

                if (symbol.Interfaces.Length < 1)
                {
                    violations.Add(
                        $"{SourceProject.Location(declaration)}: Implement an interface for the public service contract.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenAValueLikeType_WhenCheckingEquality_ThenEquatableContractsAreComplete(
            object sourceProject,
            object sourceTree)
        {
            SourceProject project = (SourceProject)sourceProject;
            SyntaxTree tree = (SyntaxTree)sourceTree;
            SemanticModel model = project.Compilation.GetSemanticModel(tree);
            List<string> violations = [];

            foreach (TypeDeclarationSyntax declaration in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                INamedTypeSymbol? symbol = model.GetDeclaredSymbol(declaration) as INamedTypeSymbol;

                if (symbol is null || !ImplementsSelfEquatable(symbol))
                {
                    continue;
                }

                bool overridesEqualsObject = symbol.GetMembers().OfType<IMethodSymbol>().Any(method =>
                    method.Name == "Equals" &&
                    method.Parameters.Length == 1 &&
                    method.Parameters[0].Type.SpecialType is SpecialType.System_Object);
                bool overridesGetHashCode = symbol.GetMembers().OfType<IMethodSymbol>()
                    .Any(method => method.Name == "GetHashCode" && method.Parameters.Length == 0);

                if (!overridesEqualsObject || !overridesGetHashCode)
                {
                    violations.Add(
                        $"{SourceProject.Location(declaration)}: Types implementing IEquatable<T> override Equals(object) and GetHashCode().");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenAnInterface_WhenCheckingPlacement_ThenEachContractHasAnImplementation(
            object sourceProject,
            object sourceTree)
        {
            SourceProject project = (SourceProject)sourceProject;
            SyntaxTree tree = (SyntaxTree)sourceTree;
            SemanticModel model = project.Compilation.GetSemanticModel(tree);
            HashSet<INamedTypeSymbol> implementedInterfaces = CollectImplementedInterfaces(project);
            List<string> violations = [];

            foreach (InterfaceDeclarationSyntax declaration in tree.GetRoot().DescendantNodes().OfType<InterfaceDeclarationSyntax>())
            {
                INamedTypeSymbol? symbol = model.GetDeclaredSymbol(declaration) as INamedTypeSymbol;

                if (symbol is null || symbol.Name.Length < 2 || !char.IsUpper(symbol.Name[1]))
                {
                    continue;
                }

                if (!implementedInterfaces.Contains(symbol, SymbolEqualityComparer.Default))
                {
                    violations.Add(
                        $"{SourceProject.Location(declaration)}: Provide an implementing type for {symbol.Name}.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        private static bool HasExemptInterfaceRole(string namespaceName)
            => namespaceName.EndsWith(".Service", StringComparison.Ordinal) ||
                namespaceName.EndsWith(".Service.Anonymisation", StringComparison.Ordinal) ||
                namespaceName.EndsWith(".Service.Generators", StringComparison.Ordinal);

        private static HashSet<INamedTypeSymbol> CollectImplementedInterfaces(SourceProject project)
        {
            HashSet<INamedTypeSymbol> implemented = new(SymbolEqualityComparer.Default);

            foreach (SyntaxTree tree in project.Trees)
            {
                SemanticModel model = project.Compilation.GetSemanticModel(tree);

                foreach (TypeDeclarationSyntax declaration in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    INamedTypeSymbol? symbol = model.GetDeclaredSymbol(declaration) as INamedTypeSymbol;

                    if (symbol is null)
                    {
                        continue;
                    }

                    foreach (INamedTypeSymbol contract in symbol.AllInterfaces)
                    {
                        implemented.Add(contract);
                    }
                }
            }

            return implemented;
        }

        private static bool ImplementsSelfEquatable(INamedTypeSymbol symbol)
            => symbol.AllInterfaces.Any(contract =>
                contract.Name == "IEquatable" &&
                contract.TypeArguments.Length == 1 &&
                SymbolEqualityComparer.Default.Equals(contract.TypeArguments[0], symbol));

        private static HashSet<INamedTypeSymbol> CollectDerivedBaseTypes(SourceProject project)
        {
            HashSet<INamedTypeSymbol> derivedFrom = new(SymbolEqualityComparer.Default);

            foreach (SyntaxTree tree in project.Trees)
            {
                SemanticModel model = project.Compilation.GetSemanticModel(tree);

                foreach (BaseTypeDeclarationSyntax declaration in tree.GetRoot().DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
                {
                    INamedTypeSymbol? symbol = model.GetDeclaredSymbol(declaration) as INamedTypeSymbol;

                    if (symbol?.BaseType is null)
                    {
                        continue;
                    }

                    derivedFrom.Add(symbol.BaseType);
                }
            }

            return derivedFrom;
        }
    }
}
