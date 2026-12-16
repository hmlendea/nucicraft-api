using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace NuciCraft.API.ArchitectureTests
{
    [TestFixture]
    public sealed class NetworkConventionTests
    {
        public static IEnumerable<TestCaseData> ProductionFiles
            => SourceProject.Files().Where(testCase => testCase.Arguments[0] is SourceProject { Name: "NuciCraft.API" });

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenASourceFile_WhenConstructingHttpClients_ThenTheSharedCreatorIsUsed(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (ObjectCreationExpressionSyntax creation in tree.GetRoot().DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
            {
                if (creation.Type.ToString() is not ("HttpClient" or "System.Net.Http.HttpClient"))
                {
                    continue;
                }

                violations.Add($"{SourceProject.Location(creation)}: Create clients through HttpClientCreator from NuciWeb.HTTP.");
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenASourceFile_WhenResolvingHostnames_ThenTheSharedNetworkUtilityNamesAreUsed(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (InvocationExpressionSyntax invocation in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                string called = invocation.Expression.ToString();

                if (called is "Dns.GetHostAddresses" or "Dns.GetHostEntry" or "Dns.GetHostName")
                {
                    violations.Add($"{SourceProject.Location(invocation)}: Use NetworkUtils from NuciWeb.HTTP for host lookups.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [TestCaseSource(nameof(ProductionFiles))]
        public void GivenASourceFile_WhenBindingListeners_ThenTheApprovedHostAddressesAreUsed(
            object sourceProject,
            object sourceTree)
        {
            SyntaxTree tree = (SyntaxTree)sourceTree;
            List<string> violations = [];

            foreach (MemberAccessExpressionSyntax access in tree.GetRoot().DescendantNodes().OfType<MemberAccessExpressionSyntax>())
            {
                if (access.Expression.ToString() == "IPAddress" &&
                    access.Name.Identifier.ValueText == "Any")
                {
                    violations.Add($"{SourceProject.Location(access)}: Bind with IPAddress.IPv6Any for IPv6-capable listeners.");
                }
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }
    }
}