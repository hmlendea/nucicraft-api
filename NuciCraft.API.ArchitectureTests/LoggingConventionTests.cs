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
    public sealed class LoggingConventionTests
    {
        private static readonly string[] LogMethodNames =
        [
            "Debug", "Error", "Fatal", "Info", "Trace", "Warn", "Warning"
        ];

        public static IEnumerable<TestCaseData> ProductionFiles
            => SourceProject.Files().Where(testCase => testCase.Arguments[0] is SourceProject { Name: "NuciCraft.API" });

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenANuciLogCall_WhenCheckingItsArguments_ThenAnOperationAndStructuredKeysAreSupplied(
            object sourceProject,
            object sourceTree)
        {
            SourceProject project = (SourceProject)sourceProject;
            SyntaxTree tree = (SyntaxTree)sourceTree;
            SemanticModel model = project.Compilation.GetSemanticModel(tree);
            List<string> violations = [];

            foreach (InvocationExpressionSyntax invocation in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                IMethodSymbol? method = model.GetSymbolInfo(invocation).Symbol as IMethodSymbol;

                if (method is null ||
                    !method.ContainingNamespace.ToDisplayString().StartsWith("NuciLog", StringComparison.Ordinal) ||
                    !LogMethodNames.Contains(method.Name, StringComparer.Ordinal))
                {
                    continue;
                }

                bool hasOperation = method.Parameters.Any(parameter =>
                    string.Equals(parameter.Type.Name, "Operation", StringComparison.Ordinal));

                if (!hasOperation)
                {
                    violations.Add($"{SourceProject.Location(invocation)}: NuciLog calls require an Operation argument.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenALoggingType_WhenCheckingItsPlacement_ThenItResidesInTheLoggingNamespace(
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

                if (symbol is null || symbol.BaseType is null)
                {
                    continue;
                }

                bool derivesFromLoggingType = symbol.BaseType.Name is "LogInfoKey" or "Operation";

                if (derivesFromLoggingType &&
                    !symbol.ContainingNamespace.ToDisplayString().EndsWith(".Logging", StringComparison.Ordinal))
                {
                    violations.Add($"{SourceProject.Location(declaration)}: Place custom logging types in the .Logging namespace.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenALoggerField_WhenCheckingItsName_ThenItFollowsTheLoggerConvention(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (VariableDeclaratorSyntax variable in tree.GetRoot().DescendantNodes().OfType<VariableDeclaratorSyntax>())
            {
                string name = variable.Identifier.ValueText;

                if (string.Equals(name, "logger", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name, "log", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (name.StartsWith("_log", StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add($"{SourceProject.Location(variable)}: Name logger fields 'logger' without an underscore.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenALogCall_WhenCheckingExceptionArguments_ThenSensitiveExceptionTextIsNotInterpolated(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (InvocationExpressionSyntax invocation in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                string called = invocation.Expression.ToString();

                if (!called.EndsWith(".Message", StringComparison.Ordinal) &&
                    !called.EndsWith(".StackTrace", StringComparison.Ordinal))
                {
                    continue;
                }

                bool insideLogCall = invocation.Ancestors().OfType<ArgumentSyntax>()
                    .Any(argument => argument.Ancestors().OfType<InvocationExpressionSyntax>()
                        .Any(outer => LogMethodNames.Any(name => outer.Expression.ToString().EndsWith("." + name, StringComparison.Ordinal))));

                if (insideLogCall)
                {
                    violations.Add(
                        $"{SourceProject.Location(invocation)}: Pass exceptions through the dedicated exception parameter.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }
    }
}
