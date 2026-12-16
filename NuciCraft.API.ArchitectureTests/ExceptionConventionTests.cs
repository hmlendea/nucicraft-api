using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace NuciCraft.API.ArchitectureTests
{
    [TestFixture]
    public sealed class ExceptionConventionTests
    {
        public static IEnumerable<TestCaseData> SourceFiles => SourceProject.Files();

        [TestCaseSource(nameof(SourceFiles))]
        public void GivenACustomExceptionType_WhenCheckingItsNameAndShape_ThenItFollowsTheExceptionContract(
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

                if (symbol is null || !DerivesFromException(symbol) ||
                    string.Equals(symbol.Name, "Exception", StringComparison.Ordinal))
                {
                    continue;
                }

                if (!symbol.Name.EndsWith("Exception", StringComparison.Ordinal))
                {
                    violations.Add($"{SourceProject.Location(declaration)}: Exception type names end with Exception.");
                }

                if (symbol.DeclaredAccessibility is not Accessibility.Public)
                {
                    violations.Add($"{SourceProject.Location(declaration)}: Declare custom exceptions public.");
                }

                bool hasInnerOverload = symbol.InstanceConstructors.Any(constructor =>
                    constructor.Parameters.Length > 0 &&
                    constructor.Parameters.Any(parameter =>
                        string.Equals(parameter.Type.Name, "Exception", StringComparison.Ordinal)));

                if (!hasInnerOverload)
                {
                    violations.Add(
                        $"{SourceProject.Location(declaration)}: Provide an inner-exception constructor overload.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(SourceFiles))]
        public void GivenASourceFile_WhenCheckingArgumentGuards_ThenNullArgumentsUseTheFrameworkGuard(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (ThrowStatementSyntax statement in tree.GetRoot().DescendantNodes().OfType<ThrowStatementSyntax>())
            {
                if (statement.Expression is not ObjectCreationExpressionSyntax creation ||
                    creation.Type.ToString() != "ArgumentNullException")
                {
                    continue;
                }

                if (creation.ArgumentList?.Arguments.Count > 0)
                {
                    violations.Add(
                        $"{SourceProject.Location(statement)}: Use ArgumentNullException.ThrowIfNull instead of manual construction.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(SourceFiles))]
        public void GivenASourceFile_WhenCheckingCasting_ThenNullableCastsPreferTheAsOperator(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (CastExpressionSyntax cast in tree.GetRoot().DescendantNodes().OfType<CastExpressionSyntax>())
            {
                if (cast.Ancestors().OfType<BinaryExpressionSyntax>().Any())
                {
                    continue;
                }

                if (!IsInsideCatchOrIsAssignable(cast))
                {
                    continue;
                }

                violations.Add($"{SourceProject.Location(cast)}: Prefer the as operator for casts that may fail.");
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        private static bool DerivesFromException(INamedTypeSymbol symbol)
        {
            INamedTypeSymbol? current = symbol.BaseType;

            while (current is not null)
            {
                if (string.Equals(current.Name, "Exception", StringComparison.Ordinal))
                {
                    return true;
                }

                current = current.BaseType;
            }

            return false;
        }

        private static bool IsInsideCatchOrIsAssignable(CastExpressionSyntax cast)
            => cast.Ancestors().OfType<CatchClauseSyntax>().Any();
    }
}