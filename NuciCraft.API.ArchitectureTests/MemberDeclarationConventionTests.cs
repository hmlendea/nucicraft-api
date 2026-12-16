using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace NuciCraft.API.ArchitectureTests
{
    [TestFixture]
    public sealed class MemberDeclarationConventionTests
    {
        public static IEnumerable<TestCaseData> ProductionFiles
            => SourceProject.Files().Where(testCase => testCase.Arguments[0] is SourceProject { Name: "NuciCraft.API" });

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenASourceFile_WhenCheckingConstants_ThenPublicConstantsAreExposedAsProperties(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (FieldDeclarationSyntax field in tree.GetRoot().DescendantNodes().OfType<FieldDeclarationSyntax>())
            {
                bool isPublicConstant = field.Modifiers.Any(token => token.Text == "public") &&
                    field.Modifiers.Any(token => token.Text == "const");

                if (isPublicConstant)
                {
                    violations.Add(
                        $"{SourceProject.Location(field)}: Declare a public constant value as a static expression-bodied property.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenASourceFile_WhenCheckingFields_ThenNoExposedMutableFieldsExist(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (FieldDeclarationSyntax field in tree.GetRoot().DescendantNodes().OfType<FieldDeclarationSyntax>())
            {
                if (!field.Modifiers.Any(token => token.Text is "public" or "protected") ||
                    field.Modifiers.Any(token => token.Text is "const" or "readonly"))
                {
                    continue;
                }

                foreach (VariableDeclaratorSyntax variable in field.Declaration.Variables)
                {
                    violations.Add(
                        $"{SourceProject.Location(variable)}: Expose a property or a constant rather than a public field.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenAType_WhenCheckingFieldOrder_ThenConstantsPrecedeStaticsAndStaticsPrecedeInstances(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (TypeDeclarationSyntax type in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                int previousSubgroup = -1;

                foreach (FieldDeclarationSyntax field in type.Members.OfType<FieldDeclarationSyntax>())
                {
                    int subgroup = FieldSubgroup(field);

                    if (subgroup < previousSubgroup)
                    {
                        violations.Add(
                            $"{SourceProject.Location(field)}: Order fields constants, static, then instance.");
                    }

                    previousSubgroup = subgroup;
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenAType_WhenCheckingOverloads_ThenOverloadsRemainAdjacent(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (TypeDeclarationSyntax type in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                HashSet<string> seen = [];
                string previousName = string.Empty;

                foreach (MethodDeclarationSyntax method in type.Members.OfType<MethodDeclarationSyntax>())
                {
                    string name = method.Identifier.ValueText;

                    if (!string.Equals(name, previousName, StringComparison.Ordinal))
                    {
                        if (!seen.Add(name))
                        {
                            violations.Add($"{SourceProject.Location(method)}: Keep method overloads adjacent.");
                        }
                    }

                    previousName = name;
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        private static int FieldSubgroup(FieldDeclarationSyntax field)
        {
            if (field.Modifiers.Any(token => token.Text == "const"))
            {
                return 0;
            }

            if (field.Modifiers.Any(token => token.Text == "static"))
            {
                return 1;
            }

            return 2;
        }
    }
}
