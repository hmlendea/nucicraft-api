using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace NuciCraft.API.ArchitectureTests
{
    [TestFixture]
    public sealed class ConfigurationConventionTests
    {
        public static IEnumerable<TestCaseData> SourceFiles => SourceProject.Files();

        [Test]
        public void GivenTheProductionConfiguration_WhenCheckingJsonKeys_ThenEveryKeyUsesCamelCase()
        {
            string path = Path.Combine(SourceProject.RepositoryRoot, "NuciCraft.API", "appsettings.json");
            Assert.That(File.Exists(path), $"Required configuration is missing: {path}.");

            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
            List<string> violations = [];

            CollectKeys(document.RootElement, string.Empty, violations);

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(SourceFiles))]
        public void GivenASourceFile_WhenCheckingSettingsClasses_ThenTheyArePublicSealedConfigurationTypes(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (ClassDeclarationSyntax declaration in tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                if (!declaration.Identifier.ValueText.EndsWith("Settings", StringComparison.Ordinal) ||
                    declaration.Identifier.ValueText == "NuciLoggerSettings")
                {
                    continue;
                }

                BaseNamespaceDeclarationSyntax? namespaceDeclaration = declaration.Ancestors()
                    .OfType<BaseNamespaceDeclarationSyntax>()
                    .FirstOrDefault();

                if (namespaceDeclaration is null ||
                    !namespaceDeclaration.Name.ToString().EndsWith(".Configuration", StringComparison.Ordinal))
                {
                    continue;
                }

                if (!declaration.Modifiers.Any(SyntaxKind.PublicKeyword))
                {
                    violations.Add($"{SourceProject.Location(declaration)}: Settings classes are public.");
                }

                if (!declaration.Modifiers.Any(SyntaxKind.SealedKeyword))
                {
                    violations.Add($"{SourceProject.Location(declaration)}: Settings classes are sealed.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(SourceFiles))]
        public void GivenASourceFile_WhenCheckingHardcodedSecrets_ThenNoCredentialsAreEmbedded(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            string[] forbiddenKeys = ["password", "passwd", "pwd", "passphrase", "secret", "connectionstring"];
            List<string> violations = [];

            foreach (VariableDeclaratorSyntax variable in tree.GetRoot().DescendantNodes().OfType<VariableDeclaratorSyntax>())
            {
                if (variable.Initializer?.Value is not LiteralExpressionSyntax literal ||
                    !literal.IsKind(SyntaxKind.StringLiteralExpression))
                {
                    continue;
                }

                string value = literal.Token.ValueText;
                string name = variable.Identifier.ValueText.ToLowerInvariant();

                if (forbiddenKeys.Any(key => name.Contains(key, StringComparison.Ordinal)) && value.Length > 0)
                {
                    violations.Add($"{SourceProject.Location(variable)}: Read credentials from configuration, not a literal.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        private static void CollectKeys(JsonElement element, string pointer, ICollection<string> violations)
        {
            if (element.ValueKind is not JsonValueKind.Object)
            {
                return;
            }

            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (property.Name.Length > 0 && char.IsUpper(property.Name[0]))
                {
                    violations.Add($"appsettings.json:{pointer}{property.Name}: Configuration keys use camelCase.");
                }

                CollectKeys(property.Value, $"{pointer}{property.Name}.", violations);
            }
        }
    }
}
