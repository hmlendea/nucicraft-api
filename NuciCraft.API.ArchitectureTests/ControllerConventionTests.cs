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
    public sealed class ControllerConventionTests
    {
        private static readonly string[] HttpVerbAttributes =
        [
            "HttpGet", "HttpPost", "HttpPut", "HttpPatch", "HttpDelete", "HttpHead", "HttpOptions"
        ];

        private static readonly string[] SingularResourceControllerNames =
        [
            "AccessControlController"
        ];

        public static IEnumerable<TestCaseData> ControllerFiles
            => SourceProject.Files().Where(testCase =>
                testCase.Arguments[0] is SourceProject { Name: "NuciCraft.API" } &&
                testCase.Arguments[1] is SyntaxTree tree &&
                tree.FilePath.Contains("/Controllers/", StringComparison.Ordinal));

        [Test]
        public void GivenTheProductionSources_WhenCheckingControllers_ThenAtLeastOneControllerExists()
        {
            string[] controllers = [.. SourceProject.All
                .Where(project => string.Equals(project.Name, "NuciCraft.API", StringComparison.Ordinal))
                .SelectMany(project => project.Trees)
                .Select(tree => tree.GetRoot())
                .SelectMany(root => root.DescendantNodes().OfType<ClassDeclarationSyntax>())
                .Select(declaration => declaration.Identifier.ValueText)
                .Where(name => name.EndsWith("Controller", StringComparison.Ordinal))];

            Assert.That(controllers, Is.Not.Empty);
            Assert.That(controllers, Does.Contain("AccessControlController"));
        }

        [TestCaseSource(nameof(ControllerFiles))]
        public void GivenAController_WhenCheckingItsName_ThenItUsesAPluralisedResourceName(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (ClassDeclarationSyntax declaration in tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                string name = declaration.Identifier.ValueText;
                Assert.That(name, Does.EndWith("Controller"), SourceProject.Location(declaration));
                string resource = name[..^"Controller".Length];

                if (SingularResourceControllerNames.Contains(name, StringComparer.Ordinal))
                {
                    continue;
                }

                if (!resource.EndsWith('s'))
                {
                    violations.Add($"{SourceProject.Location(declaration)}: Controller resources use a pluralised noun.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ControllerFiles))]
        public void GivenAControllerAction_WhenCheckingItsReturnType_ThenItReturnsTheNonGenericActionResult(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (MethodDeclarationSyntax method in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (!method.Modifiers.Any(SyntaxKind.PublicKeyword))
                {
                    continue;
                }

                string returnType = method.ReturnType.ToString();

                if (returnType is "Task<ActionResult>" or "Task<IActionResult>")
                {
                    continue;
                }

                if (returnType is not ("ActionResult" or "IActionResult"))
                {
                    violations.Add($"{SourceProject.Location(method)}: Controller actions return the non-generic ActionResult.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ControllerFiles))]
        public void GivenAControllerAction_WhenCheckingRouting_ThenEachActionDeclaresAnHttpVerb(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (MethodDeclarationSyntax method in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (!method.Modifiers.Any(SyntaxKind.PublicKeyword))
                {
                    continue;
                }

                bool hasVerb = method.AttributeLists.SelectMany(list => list.Attributes)
                    .Any(attribute => HttpVerbAttributes.Contains(attribute.Name.ToString(), StringComparer.Ordinal));

                if (!hasVerb)
                {
                    violations.Add($"{SourceProject.Location(method)}: Annotate each action with an HTTP verb attribute.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ControllerFiles))]
        public void GivenAControllerFile_WhenCheckingNaming_ThenItDeclaresASingleControllerMatchingTheFileName(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<ClassDeclarationSyntax> controllers = [.. tree.GetRoot().DescendantNodes()
                .OfType<ClassDeclarationSyntax>()
                .Where(declaration => declaration.Identifier.ValueText.EndsWith("Controller", StringComparison.Ordinal))];

            Assert.That(controllers, Has.Count.EqualTo(1), tree.FilePath);
            Assert.That(
                controllers.Single().Identifier.ValueText,
                Is.EqualTo(System.IO.Path.GetFileNameWithoutExtension(tree.FilePath)),
                tree.FilePath);
        }
    }
}
