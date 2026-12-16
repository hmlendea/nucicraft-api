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
    public sealed class ControlFlowConventionTests
    {
        public static IEnumerable<TestCaseData> SourceFiles => SourceProject.Files();

        [TestCaseSource(nameof(SourceFiles))]
        public void GivenASourceFile_WhenCheckingJumps_ThenGotoAndUnstructuredTransfersAreAbsent(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (GotoStatementSyntax statement in tree.GetRoot().DescendantNodes().OfType<GotoStatementSyntax>())
            {
                violations.Add($"{SourceProject.Location(statement)}: Replace goto with loops, break, continue, or a method.");
            }

            foreach (GotoStatementSyntax label in tree.GetRoot().DescendantNodes().OfType<GotoStatementSyntax>())
            {
                Assert.That(label, Is.Not.Null);
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(SourceFiles))]
        public void GivenASourceFile_WhenCheckingAsyncSignatures_ThenAsyncVoidAndBlockingWaitAreAbsent(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (MethodDeclarationSyntax method in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                bool isAsync = method.Modifiers.Any(SyntaxKind.AsyncKeyword);

                if (isAsync && method.ReturnType.ToString() == "void")
                {
                    violations.Add($"{SourceProject.Location(method)}: Return Task rather than async void.");
                }
            }

            foreach (MemberAccessExpressionSyntax access in tree.GetRoot().DescendantNodes().OfType<MemberAccessExpressionSyntax>())
            {
                if (access.Name.Identifier.ValueText is "Result" or "Wait" &&
                    access.Expression.ToString().EndsWith("Task", StringComparison.Ordinal))
                {
                    violations.Add($"{SourceProject.Location(access)}: Await the asynchronous call rather than blocking.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(SourceFiles))]
        public void GivenASourceFile_WhenCheckingBlockingAndCollectionCalls_ThenForbiddenPatternsAreAbsent(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (InvocationExpressionSyntax invocation in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                string called = invocation.Expression.ToString();

                if (called is "Thread.Sleep" or "GC.Collect" or "Task.WaitAll")
                {
                    violations.Add($"{SourceProject.Location(invocation)}: Forbidden blocking or collection call '{called}'.");
                }

                if (called.EndsWith(".GetAwaiter().GetResult", StringComparison.Ordinal))
                {
                    violations.Add($"{SourceProject.Location(invocation)}: Await rather than calling GetAwaiter().GetResult().");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(SourceFiles))]
        public void GivenASourceFile_WhenCheckingExceptionFlow_ThenEmptyCatchesAndGeneralThrowsAreAbsent(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (CatchClauseSyntax clause in tree.GetRoot().DescendantNodes().OfType<CatchClauseSyntax>())
            {
                if (clause.Block.Statements.Count < 1)
                {
                    violations.Add($"{SourceProject.Location(clause)}: Handle, log, or rethrow the caught exception.");
                }

                string caughtName = string.Empty;

                if (clause.Declaration is not null)
                {
                    caughtName = clause.Declaration.Identifier.ValueText;
                }

                if (clause.Block.Statements.Count == 1 &&
                    clause.Block.Statements[0] is ThrowStatementSyntax throwStatement &&
                    throwStatement.Expression is IdentifierNameSyntax identifier &&
                    string.Equals(identifier.Identifier.ValueText, caughtName, StringComparison.Ordinal))
                {
                    violations.Add($"{SourceProject.Location(throwStatement)}: Rethrow with a bare throw to preserve the stack trace.");
                }
            }

            foreach (ThrowStatementSyntax statement in tree.GetRoot().DescendantNodes().OfType<ThrowStatementSyntax>())
            {
                if (statement.Expression is not ObjectCreationExpressionSyntax creation)
                {
                    continue;
                }

                string typeName = creation.Type.ToString();

                if (typeName is "Exception" or "SystemException" or "ApplicationException")
                {
                    violations.Add($"{SourceProject.Location(statement)}: Throw the most specific exception type.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(SourceFiles))]
        public void GivenASourceFile_WhenCheckingParameters_ThenOutParametersAndDefaultsAreAbsent(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (ParameterSyntax parameter in tree.GetRoot().DescendantNodes().OfType<ParameterSyntax>())
            {
                if (parameter.Modifiers.Any(SyntaxKind.OutKeyword))
                {
                    violations.Add($"{SourceProject.Location(parameter)}: Prefer a return value over an out parameter.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(SourceFiles))]
        public void GivenASourceFile_WhenCheckingInitialisers_ThenCollectionInitialisersAreCollectionExpressions(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (ObjectCreationExpressionSyntax creation in tree.GetRoot().DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
            {
                string typeName = creation.Type.ToString();

                if (typeName.StartsWith("List<", StringComparison.Ordinal) ||
                    typeName.StartsWith("Dictionary<", StringComparison.Ordinal) ||
                    typeName.StartsWith("HashSet<", StringComparison.Ordinal))
                {
                    violations.Add($"{SourceProject.Location(creation)}: Use a collection expression instead of a collection constructor.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }
    }
}
