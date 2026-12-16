using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

using NUnit.Framework;

namespace NuciCraft.API.ArchitectureTests
{
    [TestFixture]
    public sealed class SolutionAndProjectAdditionTests
    {
        private static readonly string[] RequiredProductionPackages =
        [
            "NuciDAL", "NuciLog.Core", "NuciSecurity.HMAC", "NuciWeb.HTTP"
        ];

        [TestCaseSource(nameof(Projects))]
        public void GivenAProject_WhenCheckingFrameworkAndAnalysers_ThenTheSupportedTargetIsConfigured(string projectName)
        {
            XElement project = XElement.Load(ProjectPath(projectName));
            IEnumerable<XElement> properties = project.Descendants();

            string? targetFramework = properties.FirstOrDefault(property => property.Name.LocalName == "TargetFramework")?.Value;
            string? nullable = properties.FirstOrDefault(property => property.Name.LocalName == "Nullable")?.Value;

            Assert.That(targetFramework, Is.EqualTo("net10.0"), projectName);
            Assert.That(nullable, Is.EqualTo("enable"), projectName);
        }

        public static IEnumerable<TestCaseData> Projects
            => SourceProject.All.Select(project => new TestCaseData(project.Name));

        [Test]
        public void GivenTheProductionProject_WhenCheckingPackageReferences_ThenRequiredDependenciesArePresent()
        {
            XElement project = XElement.Load(ProjectPath("NuciCraft.API"));
            string[] packages = [.. project.Descendants("PackageReference")
                .Select(reference => (string?)reference.Attribute("Include"))
                .Where(name => name is not null)
                .Select(name => name!)];

            foreach (string required in RequiredProductionPackages)
            {
                Assert.That(packages, Does.Contain(required), $"NuciCraft.API must depend on {required}.");
            }
        }

        [TestCaseSource(nameof(Projects))]
        public void GivenAProject_WhenCheckingPackageVersionDeclaration_ThenEachReferenceDeclaresAVersion(string projectName)
        {
            XElement project = XElement.Load(ProjectPath(projectName));
            string[] missingVersions = [.. project.Descendants("PackageReference")
                .Where(reference => reference.Attribute("Version") is null &&
                    reference.Attribute("VersionOverride") is null)
                .Select(reference => (string?)reference.Attribute("Include"))
                .Where(name => name is not null)
                .Select(name => name!)];

            Assert.That(missingVersions, Is.Empty, $"{projectName}: {string.Join(", ", missingVersions)}");
        }

        [Test]
        public void GivenTheSolution_WhenCheckingTestProjectFlags_ThenEveryTestProjectDeclaresItsFlags()
        {
            IEnumerable<XElement> solutionProjects = XDocument
                .Load(Path.Combine(SourceProject.RepositoryRoot, "NuciCraft.API.slnx"))
                .Descendants("Project");

            foreach (XElement project in solutionProjects)
            {
                string? path = (string?)project.Attribute("Path");
                Assert.That(path, Is.Not.Null);

                if (path!.Contains("Tests", StringComparison.Ordinal))
                {
                    XElement projectFile = XElement.Load(Path.Combine(SourceProject.RepositoryRoot, path));
                    string? isTestProject = projectFile.Descendants()
                        .FirstOrDefault(property => property.Name.LocalName == "IsTestProject")?.Value;
                    string? excludeFromCoverage = projectFile.Descendants()
                        .FirstOrDefault(property => property.Name.LocalName == "ExcludeFromCodeCoverage")?.Value;

                    Assert.That(isTestProject, Is.EqualTo("true"), path);
                    Assert.That(excludeFromCoverage, Is.EqualTo("true"), path);
                }
            }
        }

        private static string ProjectPath(string projectName)
            => Path.Combine(SourceProject.RepositoryRoot, projectName, $"{projectName}.csproj");
    }
}