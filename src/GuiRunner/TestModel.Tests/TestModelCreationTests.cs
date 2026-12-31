// ***********************************************************************
// Copyright (c) Charlie Poole and TestCentric contributors.
// Licensed under the MIT License. See LICENSE file in root directory.
// ***********************************************************************

using System.Collections.Generic;
using System.IO;
using NSubstitute;
using NUnit.Engine;
using NUnit.Framework;
using TestCentric.Gui.Model.Fakes;
using TestCentric.Tests;
using PackageSettings = NUnit.Engine.PackageSettings;
using SettingDefinitions = NUnit.Common.SettingDefinitions;

namespace TestCentric.Gui.Model
{
    public class TestModelCreationTests
    {
        private static readonly string PROJECT_PATH = Path.GetFullPath("dummy.tcproj");

        // Tracing writes a log file in the work directory, so cases that trace use a real one.
        private static readonly string TRACE_WORK_DIRECTORY =
            Path.Combine(Path.GetTempPath(), "TestCentric.Gui.Model.Tests", "WorkDirectory");

        private ITestModel _model = null!;
        private GuiOptions _options = null!;
        private ITestEngine _engine = null!;

        [TestCaseSource(nameof(TestCases))]
        public void CreateTestModelForAssembly(params string[] args)
        {
            CreateTestModel(args);

            // Create Project in memory, without saving
            _model.CreateNewProject(PROJECT_PATH, _options);

            CheckProjectAndPackageSettings();
        }

        [TestCaseSource(nameof(TestCases))]
        public void CreateTestModelForTestProject(params string[] args)
        {
            CreateTestModel(args);

            // Create, Save and then Open Project
            _model.CreateNewProject("MyProject", _options).SaveAs(PROJECT_PATH);
            _model.OpenExistingProject(PROJECT_PATH);

            CheckProjectAndPackageSettings();
        }

        [Test]
        public void CreateTestModel_TracingWithMissingWorkDirectory_CreatesIt()
        {
            string workDirectory = Path.Combine(TRACE_WORK_DIRECTORY, Path.GetRandomFileName());
            Assert.That(workDirectory, Does.Not.Exist);

            CreateTestModel(["dummy.dll", "--trace=Error", $"--work={workDirectory}"]);

            Assert.That(workDirectory, Does.Exist);
        }

        [Test]
        public void CreateTestModel_AvailableAgents_AreTheInstalledAgentLaunchers()
        {
            var model = CreateTestModelWithExtensions(
                new ExtensionInfo { Path = "/NUnit/Engine/AgentLaunchers", TypeName = "Agent1" },
                new ExtensionInfo { Path = "/NUnit/Engine/ResultWriters", TypeName = "Writer" },
                new ExtensionInfo { Path = "/NUnit/Engine/AgentLaunchers", TypeName = "Agent2" });

            Assert.That(model.AvailableAgents, Is.EqualTo(new[] { "Agent1", "Agent2" }));
        }

        [TestCase("NUnit.Engine.Services.ProjectLoaders.NUnitProjectLoader", ".nunit", true, false)]
        [TestCase("NUnit.Engine.Services.ProjectLoaders.VisualStudioProjectLoader", ".sln", false, true)]
        public void CreateTestModel_ProjectLoaderInstalled_ProjectsAreSupported(
            string typeName, string fileExtension, bool nunitSupport, bool visualStudioSupport)
        {
            var model = CreateTestModelWithExtensions(
                new ExtensionInfo
                {
                    Path = "/NUnit/Engine/ProjectLoaders",
                    TypeName = typeName,
                    Properties = new Dictionary<string, IReadOnlyList<string>> { ["FileExtension"] = new[] { fileExtension } }
                });

            Assert.That(model.SupportedProjectExtensions, Is.EqualTo(new[] { fileExtension }));
            Assert.That(model.NUnitProjectSupport, Is.EqualTo(nunitSupport));
            Assert.That(model.VisualStudioSupport, Is.EqualTo(visualStudioSupport));
        }

        private static ITestModel CreateTestModelWithExtensions(params ExtensionInfo[] extensions)
        {
            ITestEngine engine = new MockTestEngine();
            ((ExtensionService)engine.Services.GetService<IExtensionService>()).AddExtensions(extensions);

            return TestModel.CreateTestModel(engine);
        }

        private void CreateTestModel(string[] args)
        {
            _options = new GuiOptions(args);
            _engine = new MockTestEngine();
            _model = TestModel.CreateTestModel(_engine, _options);

            Assert.That(_model, Is.Not.Null, "Unable to create TestModel");
        }

        private void CheckProjectAndPackageSettings()
        {
            Assert.That(_model.TestCentricProject!.ProjectPath, Is.EqualTo(PROJECT_PATH));
            Assert.That(_engine.WorkDirectory, Is.EqualTo(_options.WorkDirectory));
            Assert.That(_engine.InternalTraceLevel.ToString(), Is.EqualTo(_options.InternalTraceLevel ?? "Off"));

            var packageChecker = new PackageSettingsChecker(_model.TopLevelPackage!.Settings);

            packageChecker.CheckSetting(_options.MaxAgents, SettingDefinitions.MaxAgents.Name);
            packageChecker.CheckSetting(_options.RunAsX86, SettingDefinitions.RunAsX86.Name);

            if (_options.TestParameters.Count > 0)
            {
                string[] parms = new string[_options.TestParameters.Count];
                int index = 0;
                foreach (string key in _options.TestParameters.Keys)
                    parms[index++] = $"{key}={_options.TestParameters[key]}";

                packageChecker.CheckSetting(_options.TestParameters, SettingDefinitions.TestParametersDictionary.Name);
            }
        }

        private class PackageSettingsChecker
        {
            PackageSettings _settings;

            public PackageSettingsChecker(PackageSettings settings)
            {
                _settings = settings;
            }

            public void CheckSetting(bool option, string key)
            {
                if (option || _settings.HasSetting(key))
                {
                    Assert.That(_settings.GetSetting(key), Is.EqualTo(option));
                }
            }

            public void CheckSetting<T>(T option, string key)
            {
                if (option != null)
                {
                    Assert.That(_settings.HasSetting(key));
                    Assert.That(_settings.GetSetting(key), Is.EqualTo(option));
                }
                else
                    Assert.That(_settings.HasSetting(key), Is.False);
            }
        }

        static string[][] TestCases = [
            ["dummy.dll"],
            ["dummy.dll", "--work=/Path/To/Directory"],
            ["dummy.dll", "--trace=Off"],
            ["dummy.dll", "--trace=Error", $"--work={TRACE_WORK_DIRECTORY}"],
            ["dummy.dll", "--trace=Warning"],
            ["dummy.dll", "--trace=Info", $"--work={TRACE_WORK_DIRECTORY}"],
            ["dummy.dll", "--trace=Debug"],
            ["dummy.dll", "--work=/Some/Directory", "--agents:32"],
            ["dummy.dll", "--agents:5"],
            ["dummy.dll", "--X86"],
            ["dummy.dll", "--param:X=5"],
            ["dummy.dll", "--param:X=5", "-p:Y=7"]
        ];
    }
}
