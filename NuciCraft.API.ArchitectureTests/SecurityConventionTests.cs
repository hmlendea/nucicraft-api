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
    public sealed class SecurityConventionTests
    {
        private static readonly string[] InsecureDeserialisers =
        [
            "BinaryFormatter", "NetDataContractSerializer", "SoapFormatter", "LosFormatter", "ObjectStateFormatter"
        ];

        public static IEnumerable<TestCaseData> SourceFiles => SourceProject.Files();

        public static IEnumerable<TestCaseData> ProductionFiles
            => SourceProject.Files().Where(testCase => testCase.Arguments[0] is SourceProject { Name: "NuciCraft.API" });

        [TestCaseSource(nameof(SourceFiles))]
        public void GivenASourceFile_WhenCheckingInsecureDeserialisation_ThenInsecureDeserialisersAreAbsent(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (ObjectCreationExpressionSyntax creation in tree.GetRoot().DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
            {
                if (InsecureDeserialisers.Contains(creation.Type.ToString(), StringComparer.Ordinal))
                {
                    violations.Add($"{SourceProject.Location(creation)}: Never deserialise with an insecure deserialiser.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(SourceFiles))]
        public void GivenASourceFile_WhenCheckingTlsConfiguration_ThenCertificateValidationIsNeverDisabled(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (MemberAccessExpressionSyntax access in tree.GetRoot().DescendantNodes().OfType<MemberAccessExpressionSyntax>())
            {
                if (access.Name.Identifier.ValueText is "DangerousAcceptAnyServerCertificateValidator" or "AllowAnyOrigin")
                {
                    violations.Add($"{SourceProject.Location(access)}: Never disable certificate validation or permit all origins.");
                }
            }

            foreach (MemberAccessExpressionSyntax access in tree.GetRoot().DescendantNodes().OfType<MemberAccessExpressionSyntax>())
            {
                if (access.Name.Identifier.ValueText == "None" &&
                    access.Expression.ToString().EndsWith("AuthenticationTypes", StringComparison.Ordinal))
                {
                    violations.Add($"{SourceProject.Location(access)}: Authenticate LDAP connections; never use AuthenticationTypes.None.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenASourceFile_WhenCheckingPlatformCalls_ThenForbiddenApisAreAbsent(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (InvocationExpressionSyntax invocation in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                string called = invocation.Expression.ToString();

                if (called is "Process.Start" or "CoSetProxyBlanket" or "CoInitializeSecurity" or "GC.Collect")
                {
                    violations.Add($"{SourceProject.Location(invocation)}: Forbidden platform call '{called}'.");
                }
            }

            foreach (UnsafeStatementSyntax statement in tree.GetRoot().DescendantNodes().OfType<UnsafeStatementSyntax>())
            {
                violations.Add($"{SourceProject.Location(statement)}: Avoid unsafe code; review any genuine necessity.");
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenASourceFile_WhenCheckingHardcodedAddresses_ThenNoPrivateAddressesAreEmbedded(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (LiteralExpressionSyntax literal in tree.GetRoot().DescendantNodes().OfType<LiteralExpressionSyntax>())
            {
                if (!literal.IsKind(SyntaxKind.StringLiteralExpression))
                {
                    continue;
                }

                string value = literal.Token.ValueText;

                if (IsHardcodedAddress(value))
                {
                    violations.Add($"{SourceProject.Location(literal)}: Read addresses from configuration, not literals.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenASourceFile_WhenCheckingRandomness_ThenSystemRandomIsNotConstructedForSecurityValues(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (ObjectCreationExpressionSyntax creation in tree.GetRoot().DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
            {
                if (creation.Type.ToString() is "Random" or "System.Random")
                {
                    violations.Add($"{SourceProject.Location(creation)}: Use RandomNumberGenerator for security-sensitive values.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        private static bool IsHardcodedAddress(string value)
        {
            string[] segments = value.Split('.');

            if (segments.Length != 4)
            {
                return false;
            }

            if (!segments.All(segment => int.TryParse(segment, out int parsed) && parsed is >= 0 and <= 255))
            {
                return false;
            }

            return !value.StartsWith("127.", StringComparison.Ordinal) &&
                !value.StartsWith("192.0.2.", StringComparison.Ordinal) &&
                !value.StartsWith("198.51.100.", StringComparison.Ordinal) &&
                !value.StartsWith("203.0.113.", StringComparison.Ordinal);
        }
    }
}