// ***********************************************************************
// Copyright (c) Charlie Poole and TestCentric contributors.
// Licensed under the MIT License. See LICENSE file in root directory.
// ***********************************************************************

using System;
using System.Collections.Generic;
using NUnit.Engine;

namespace TestCentric.Gui.Model.Fakes
{
    public class ExtensionService : IExtensionService
    {
        private readonly List<ExtensionPointInfo> _extensionPoints;
        private readonly List<ExtensionInfo> _extensions = new List<ExtensionInfo>();

        public ExtensionService()
        {
            // ExtensionPoints are all known, so we add in constructor. Extensions
            // may vary, so we use a method to add them.
            _extensionPoints =
            [
                CreateExtensionPoint("/NUnit/Engine/TestEventListeners", "NUnit.Engine.ITestEventListener", "Allows an extension to process progress reports and other events from the test."),
                CreateExtensionPoint("/NUnit/Engine/DriverFactories", "NUnit.Engine.Extensibility.IDriverFactory", "Supplies a driver to run tests that use a specific test framework."),
                CreateExtensionPoint("/NUnit/Engine/ProjectLoaders", "NUnit.Engine.Extensibility.IProjectLoader", "Recognizes and loads assemblies from various types of project formats."),
                CreateExtensionPoint("/NUnit/Engine/ResultWriters", "NUnit.Engine.Extensibility.IResultWriter", "Supplies a writer to write the result of a test to a file using a specific format.")
            ];
        }

        public void AddExtensions(params ExtensionInfo[] extensions)
        {
            _extensions.AddRange(extensions);
        }

        public IEnumerable<ExtensionPointInfo> ExtensionPoints => _extensionPoints;

        public IEnumerable<ExtensionInfo> Extensions => _extensions;

        public void InstallExtensions()
        {
        }

        public void EnableExtension(string typeName, bool enabled)
        {
        }

        public void FindExtensionAssemblies(string initialDirectory)
        {
            throw new NotImplementedException();
        }

        public IEnumerable<T> GetExtensions<T>()
        {
            throw new NotImplementedException();
        }

        private static ExtensionPointInfo CreateExtensionPoint(string path, string typeName, string description) =>
            new ExtensionPointInfo { Path = path, TypeName = typeName, Description = description };
    }
}
