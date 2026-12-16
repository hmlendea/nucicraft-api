using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace NuciCraft.API.ArchitectureTests
{
    [TestFixture]
    public sealed class CollectionConventionTests
    {
        private static readonly string[] CollectionInterfaces =
        [
            "HashSet", "ICollection", "IList", "IReadOnlyCollection", "IReadOnlyList", "List"
        ];

        private static readonly string[] XmlSerialisedListProperties = ["SignIds"];

        public static IEnumerable<TestCaseData> ProductionFiles
            => SourceProject.Files().Where(testCase => testCase.Arguments[0] is SourceProject { Name: "NuciCraft.API" });

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenAPublicMember_WhenCheckingItsCollectionContract_ThenIEnumerableIsUsed(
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

                if (symbol is null || !IsPublicOrProtected(symbol.DeclaredAccessibility))
                {
                    continue;
                }

                if (method.Identifier.ValueText == "GenerateDefaultSignIds")
                {
                    continue;
                }

                if (IsConcreteCollectionReturn(method.ReturnType))
                {
                    violations.Add(
                        $"{SourceProject.Location(method)}: Declare IEnumerable<T> for public collection returns.");
                }

                foreach (ParameterSyntax parameter in method.ParameterList.Parameters)
                {
                    if (IsConcreteCollectionType(parameter.Type))
                    {
                        violations.Add(
                            $"{SourceProject.Location(parameter)}: Declare IEnumerable<T> for public collection parameters.");
                    }
                }
            }

            foreach (PropertyDeclarationSyntax property in tree.GetRoot().DescendantNodes().OfType<PropertyDeclarationSyntax>())
            {
                IPropertySymbol? symbol = model.GetDeclaredSymbol(property) as IPropertySymbol;

                if (symbol is null || !IsPublicOrProtected(symbol.DeclaredAccessibility))
                {
                    continue;
                }

                if (symbol.Type.Name != "List")
                {
                    continue;
                }

                if (XmlSerialisedListProperties.Contains(symbol.Name, StringComparer.Ordinal))
                {
                    continue;
                }

                violations.Add($"{SourceProject.Location(property)}: Use IEnumerable<T> for public collection properties.");
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenASourceFile_WhenCheckingCollectionQueries_ThenSimplifiedLinqIsUsed(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (InvocationExpressionSyntax invocation in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (invocation.Expression is MemberAccessExpressionSyntax access &&
                    access.Name.Identifier.ValueText == "Any" &&
                    access.Expression is InvocationExpressionSyntax inner &&
                    inner.Expression is MemberAccessExpressionSyntax innerAccess &&
                    innerAccess.Name.Identifier.ValueText == "Where")
                {
                    violations.Add(
                        $"{SourceProject.Location(invocation)}: Use Any(predicate) instead of Where(predicate).Any().");
                }
            }

            foreach (BinaryExpressionSyntax expression in tree.GetRoot().DescendantNodes().OfType<BinaryExpressionSyntax>())
            {
                string text = expression.ToString();

                if (text.Contains(".Count() == 0", StringComparison.Ordinal) ||
                    text.Contains(".Count() > 0", StringComparison.Ordinal))
                {
                    violations.Add($"{SourceProject.Location(expression)}: Use Any() to test for elements.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenASourceFile_WhenCheckingPublicStatics_ThenMutableCollectionsAreNotExposed(
            object sourceProject,
            object sourceTree)
        {
            SourceProject project = (SourceProject)sourceProject;
            SyntaxTree tree = (SyntaxTree)sourceTree;
            SemanticModel model = project.Compilation.GetSemanticModel(tree);
            List<string> violations = [];

            foreach (VariableDeclaratorSyntax variable in tree.GetRoot().DescendantNodes().OfType<VariableDeclaratorSyntax>())
            {
                if (variable.Parent?.Parent is not FieldDeclarationSyntax field)
                {
                    continue;
                }

                bool isPublicStatic = field.Modifiers.Any(token => token.Text == "public") &&
                    field.Modifiers.Any(token => token.Text == "static");

                if (!isPublicStatic)
                {
                    continue;
                }

                IFieldSymbol? symbol = model.GetDeclaredSymbol(variable) as IFieldSymbol;

                if (symbol is null)
                {
                    continue;
                }

                if (symbol.Type is IArrayTypeSymbol or { Name: "List" } or { Name: "Dictionary" })
                {
                    violations.Add(
                        $"{SourceProject.Location(variable)}: Expose immutable values instead of a public static mutable collection.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        private static bool IsConcreteCollectionReturn(TypeSyntax returnType)
            => returnType is GenericNameSyntax generic &&
                CollectionInterfaces.Contains(generic.Identifier.ValueText, StringComparer.Ordinal);

        private static bool IsConcreteCollectionType(TypeSyntax? type)
            => type is GenericNameSyntax generic &&
                CollectionInterfaces.Contains(generic.Identifier.ValueText, StringComparer.Ordinal);

        private static bool IsPublicOrProtected(Accessibility accessibility)
            => accessibility is Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal;
    }
}