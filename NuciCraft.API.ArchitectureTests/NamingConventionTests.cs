using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace NuciCraft.API.ArchitectureTests
{
    [TestFixture]
    public sealed class NamingConventionTests
    {
        private static readonly string[] BclAliasNames =
        [
            "Boolean", "Byte", "Char", "Decimal", "Double", "Int16", "Int32", "Int64",
            "Object", "SByte", "Single", "String", "UInt16", "UInt32", "UInt64"
        ];

        private static readonly string[] ForbiddenBooleanNames =
        [
            "check", "flag", "result"
        ];

        private static readonly Dictionary<string, string[]> NamespaceSuffixes = new()
        {
            { "NuciCraft.API.Configuration", ["Settings"] },
            { "NuciCraft.API.Controllers", ["Controller"] },
            { "NuciCraft.API.DataAccess.DataObjects", ["DataObject", "Entity", "EntityBase", "Extensions"] },
            { "NuciCraft.API.Requests", ["Request"] },
            { "NuciCraft.API.Responses", ["Response"] },
            { "NuciCraft.API.Service.Mapping", ["MappingExtensions"] },
            { "NuciCraft.API.Service.Mappings", ["MappingExtensions"] }
        };

        public static IEnumerable<TestCaseData> ProductionFiles
            => SourceProject.Files().Where(testCase => testCase.Arguments[0] is SourceProject { Name: "NuciCraft.API" });

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenASourceFile_WhenCheckingBuiltInTypes_ThenKeywordAliasesAreUsed(
            object sourceProject,
            object sourceTree)
        {
            SourceProject project = (SourceProject)sourceProject;
            SyntaxTree tree = (SyntaxTree)sourceTree;
            SemanticModel model = project.Compilation.GetSemanticModel(tree);
            List<string> violations = [];

            foreach (IdentifierNameSyntax name in tree.GetRoot().DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                if (!BclAliasNames.Contains(name.Identifier.ValueText, StringComparer.Ordinal))
                {
                    continue;
                }

                INamedTypeSymbol? symbol = model.GetSymbolInfo(name).Symbol as INamedTypeSymbol;

                if (symbol is null || symbol.SpecialType is SpecialType.None)
                {
                    continue;
                }

                violations.Add(
                    $"{SourceProject.Location(name)}: Use the built-in alias for '{name.Identifier.ValueText}'.");
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenASourceFile_WhenCheckingPublicMembers_ThenIdentifiersBeginUppercase(
            object sourceProject,
            object sourceTree)
        {
            SourceProject project = (SourceProject)sourceProject;
            SyntaxTree tree = (SyntaxTree)sourceTree;
            SemanticModel model = project.Compilation.GetSemanticModel(tree);
            List<string> violations = [];

            foreach (MemberDeclarationSyntax member in tree.GetRoot().DescendantNodes().OfType<MemberDeclarationSyntax>())
            {
                ISymbol? symbol = model.GetDeclaredSymbol(member);

                if (symbol is null || IsExemptFromUppercase(symbol))
                {
                    continue;
                }

                if (symbol.Name.Length < 1 || !char.IsLower(symbol.Name[0]))
                {
                    continue;
                }

                violations.Add($"{SourceProject.Location(member)}: Public and protected members begin uppercase.");
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenASourceFile_WhenCheckingPrivateFields_ThenCamelCaseWithoutUnderscoreIsUsed(
            object sourceProject,
            object sourceTree)
        {
            SourceProject project = (SourceProject)sourceProject;
            SyntaxTree tree = (SyntaxTree)sourceTree;
            SemanticModel model = project.Compilation.GetSemanticModel(tree);
            List<string> violations = [];

            foreach (FieldDeclarationSyntax field in tree.GetRoot().DescendantNodes().OfType<FieldDeclarationSyntax>())
            {
                foreach (VariableDeclaratorSyntax variable in field.Declaration.Variables)
                {
                    IFieldSymbol? symbol = model.GetDeclaredSymbol(variable) as IFieldSymbol;
                    Assert.That(symbol, Is.Not.Null, SourceProject.Location(variable));

                    if (symbol!.DeclaredAccessibility is Accessibility.Public or
                        Accessibility.Protected or
                        Accessibility.ProtectedOrInternal)
                    {
                        continue;
                    }

                    if (symbol.IsStatic)
                    {
                        continue;
                    }

                    if (symbol.Name.StartsWith('_'))
                    {
                        violations.Add($"{SourceProject.Location(variable)}: Private fields omit the underscore prefix.");
                        continue;
                    }

                    if (symbol.Name.Length > 0 && !char.IsLower(symbol.Name[0]))
                    {
                        violations.Add($"{SourceProject.Location(variable)}: Private fields use camelCase.");
                    }
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenASourceFile_WhenCheckingRoleNames_ThenDeclaredTypesMatchTheirNamespaceRole(
            object sourceProject,
            object sourceTree)
        {
            SourceProject project = (SourceProject)sourceProject;
            SyntaxTree tree = (SyntaxTree)sourceTree;
            SemanticModel model = project.Compilation.GetSemanticModel(tree);
            List<string> violations = [];

            foreach (BaseTypeDeclarationSyntax declaration in tree.GetRoot().DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
            {
                ISymbol? declared = model.GetDeclaredSymbol(declaration);
                Assert.That(declared, Is.Not.Null, SourceProject.Location(declaration));
                INamedTypeSymbol symbol = (INamedTypeSymbol)declared!;
                string actualNamespace = symbol.ContainingNamespace.ToDisplayString();

                if (!NamespaceSuffixes.TryGetValue(actualNamespace, out string[]? suffixes))
                {
                    continue;
                }

                if (suffixes.Any(suffix => symbol.Name.EndsWith(suffix, StringComparison.Ordinal)))
                {
                    continue;
                }

                violations.Add(
                    $"{SourceProject.Location(declaration)}: '{symbol.Name}' must use one of " +
                    $"the {actualNamespace} role suffixes ({string.Join(", ", suffixes)}).");
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenASourceFile_WhenCheckingBooleanMembers_ThenForbiddenNamesAreAbsent(
            object sourceProject,
            object sourceTree)
        {
            SourceProject project = (SourceProject)sourceProject;
            SyntaxTree tree = (SyntaxTree)sourceTree;
            SemanticModel model = project.Compilation.GetSemanticModel(tree);
            List<string> violations = [];

            foreach (MemberDeclarationSyntax member in tree.GetRoot().DescendantNodes().OfType<MemberDeclarationSyntax>())
            {
                ISymbol? symbol = model.GetDeclaredSymbol(member);

                if (symbol is not IPropertySymbol and not IFieldSymbol)
                {
                    continue;
                }

                ITypeSymbol? type = symbol switch
                {
                    IPropertySymbol property => property.Type,
                    IFieldSymbol field => field.Type,
                    _ => null
                };

                if (type is null || type.SpecialType is not SpecialType.System_Boolean)
                {
                    continue;
                }

                if (!ForbiddenBooleanNames.Contains(symbol.Name, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                violations.Add($"{SourceProject.Location(member)}: Boolean members never use flag, check, or result.");
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        private static bool IsExemptFromUppercase(ISymbol symbol)
        {
            if (symbol.DeclaredAccessibility is not (Accessibility.Public or
                Accessibility.Protected or
                Accessibility.ProtectedOrInternal))
            {
                return true;
            }

            if (symbol is IMethodSymbol method &&
                method.MethodKind is MethodKind.Constructor or
                    MethodKind.StaticConstructor or
                    MethodKind.Destructor or
                    MethodKind.UserDefinedOperator or
                    MethodKind.Conversion)
            {
                return true;
            }

            return symbol is IFieldSymbol { IsConst: true };
        }
    }
}
