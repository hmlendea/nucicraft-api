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
    public sealed class SerialisationConventionTests
    {
        public static IEnumerable<TestCaseData> ProductionFiles
            => SourceProject.Files().Where(testCase => testCase.Arguments[0] is SourceProject { Name: "NuciCraft.API" });

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenATransportContract_WhenCheckingIdentifierProperties_ThenTheySerialiseAsId(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            CompilationUnitSyntax root = (CompilationUnitSyntax)tree.GetRoot();
            BaseNamespaceDeclarationSyntax namespaceDeclaration = root.DescendantNodes()
                .OfType<BaseNamespaceDeclarationSyntax>()
                .First();
            string namespaceName = namespaceDeclaration.Name.ToString();
            bool isTransportContract = namespaceName.EndsWith(".Requests", StringComparison.Ordinal) ||
                namespaceName.EndsWith(".Responses", StringComparison.Ordinal);

            if (!isTransportContract)
            {
                Assert.Ignore("The rule targets transport contracts only.");
            }

            List<string> violations = [];

            foreach (PropertyDeclarationSyntax property in tree.GetRoot().DescendantNodes().OfType<PropertyDeclarationSyntax>())
            {
                if (!property.Identifier.ValueText.EndsWith("Identifier", StringComparison.Ordinal))
                {
                    continue;
                }

                bool hasSerialisedName = property.AttributeLists.SelectMany(list => list.Attributes)
                    .Any(attribute => attribute.Name.ToString() is "JsonPropertyName" or "JsonIgnore");

                if (!hasSerialisedName)
                {
                    violations.Add(
                        $"{SourceProject.Location(property)}: Identifier properties declare JsonPropertyName or JsonIgnore.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenASourceFile_WhenCheckingJsonOptions_ThenTheyAreCachedInStaticReadonlyFields(
            object sourceProject,
            object sourceTree)
        {
            SourceProject project = (SourceProject)sourceProject;
            SyntaxTree tree = (SyntaxTree)sourceTree;
            SemanticModel model = project.Compilation.GetSemanticModel(tree);
            List<string> violations = [];

            foreach (BaseObjectCreationExpressionSyntax creation in tree.GetRoot().DescendantNodes().OfType<BaseObjectCreationExpressionSyntax>())
            {
                if (!string.Equals(
                    model.GetTypeInfo(creation).Type?.ToDisplayString(),
                    "System.Text.Json.JsonSerializerOptions",
                    StringComparison.Ordinal))
                {
                    continue;
                }

                FieldDeclarationSyntax? field = creation.Ancestors().OfType<FieldDeclarationSyntax>().FirstOrDefault();
                IFieldSymbol? symbol = field?.Declaration.Variables.Select(variable => model.GetDeclaredSymbol(variable))
                    .OfType<IFieldSymbol>().FirstOrDefault();

                if (symbol is null || !symbol.IsStatic || !symbol.IsReadOnly)
                {
                    violations.Add($"{SourceProject.Location(creation)}: Cache serializer options in a static readonly field.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenASourceFile_WhenCheckingDateOperations_ThenAFormatOrProviderIsSupplied(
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

                if (method is null)
                {
                    continue;
                }

                string declaringType = method.ContainingType.ToDisplayString();

                if (declaringType is not ("System.DateTime" or "System.DateTimeOffset") ||
                    method.Name is not ("Parse" or "TryParse" or "ParseExact" or "TryParseExact" or "ToString"))
                {
                    continue;
                }

                bool hasProvider = method.Parameters.Any(parameter =>
                    string.Equals(parameter.Type.Name, "IFormatProvider", StringComparison.Ordinal));
                bool hasFormat = method.Parameters.Any(parameter =>
                    string.Equals(parameter.Name, "format", StringComparison.Ordinal));

                if (!hasProvider && !hasFormat)
                {
                    violations.Add($"{SourceProject.Location(invocation)}: Date operations require a format or provider.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }
    }
}
