// ***********************************************************************
// Copyright (c) Charlie Poole and TestCentric contributors.
// Licensed under the MIT License. See LICENSE file in root directory.
// ***********************************************************************

using System;
using System.Drawing;
using System.Windows.Forms;
using TestCentric.Gui.Elements;

namespace TestCentric.Gui.Views
{
    public interface IErrorsAndFailuresView
    {
        event EventHandler SplitterPositionChanged;
        event EventHandler SourceCodeSplitterDistanceChanged;
        event EventHandler SourceCodeSplitOrientationChanged;
        event EventHandler SourceCodeDisplayChanged;

        /// <summary>
        /// Executed when the user asks to select the currently listed test in the test tree
        /// </summary>
        ICommand SelectInTreeCommand { get; }

        /// <summary>
        /// Id of the test of the currently selected list entry, or null if nothing is selected
        /// </summary>
        string? SelectedTestId { get; }

        string Header { get; set; }

        bool EnableToolTips { get; set; }
        int SplitterPosition { get; set; }
        float SourceCodeSplitterDistance { get; set; }
        Orientation SourceCodeSplitOrientation { get; set; }
        bool SourceCodeDisplay { get; set; }

        ITestResultSubView TestResultSubView { get; }
        ITestOutputSubView TestOutputSubView { get; }

        void Clear();
        void AddResult(string status, string testName, string? message, string? stackTrace, string testId);
    }
}
