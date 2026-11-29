// ***********************************************************************
// Copyright (c) Charlie Poole and TestCentric contributors.
// Licensed under the MIT License. See LICENSE file in root directory.
// ***********************************************************************

using System;
using System.Windows.Forms;

namespace TestCentric.Gui.Presenters
{
    using Model;
    using Model.Settings;
    using Views;

    public class ErrorsAndFailuresPresenter
    {
        private IErrorsAndFailuresView _view;
        private ITestModel _model;
        private IUserSettings _settings;

        private ITestItem? _selectedItem;
        private ResultNode? _selectedResult;
        private ITestResultSubViewPresenter _testSubViewPresenter;

        public ErrorsAndFailuresPresenter(IErrorsAndFailuresView view, ITestModel model) :
            this(view, model, new TestResultSubViewPresenter(view.TestResultSubView, model))
        {
        }

        public ErrorsAndFailuresPresenter(IErrorsAndFailuresView view, ITestModel model, ITestResultSubViewPresenter testResultSubViewPresenter)
        {
            _view = view;
            _model = model;
            _settings = model.Settings;

            _view.SplitterPosition = _settings.Gui.ErrorDisplay.SplitterPosition;
            _view.EnableToolTips = _settings.Gui.ErrorDisplay.ToolTipsEnabled;

            var orientation = _settings.Gui.ErrorDisplay.SourceCodeSplitterOrientation;
            _view.SourceCodeSplitOrientation = orientation;
            _view.SourceCodeSplitterDistance = orientation == Orientation.Vertical
                ? _settings.Gui.ErrorDisplay.SourceCodeVerticalSplitterPosition
                : _settings.Gui.ErrorDisplay.SourceCodeHorizontalSplitterPosition;

            _view.SourceCodeDisplay = _settings.Gui.ErrorDisplay.SourceCodeDisplay;

            _testSubViewPresenter = testResultSubViewPresenter;

            WireUpEvents();
        }

        private bool _isSelectingInTree;

        private void WireUpEvents()
        {
            // Events that arise in the model

            _model.Events.TestLoaded += (e) => ClearDisplay();
            _model.Events.TestUnloaded += (e) => ClearDisplay();
            _model.Events.RunStarting += (e) => ClearDisplay();

            _model.Events.TestFinished += (TestResultEventArgs e) => OnNewResult(e.Result);
            _model.Events.SuiteFinished += (TestResultEventArgs e) => OnNewResult(e.Result);
            _model.Events.RunFinished += (TestResultEventArgs e) =>
            {
                if (_selectedItem is TestGroup)
                    InitializeTestResultSubView();
            };

            _model.Events.SelectedItemChanged += (TestItemEventArgs e) =>
            {
                // Selecting a listed test in the tree must not replace the list the user is navigating
                if (_isSelectingInTree)
                    return;

                _selectedItem = e.TestItem;
                var testNode = e.TestItem as TestNode;
                _selectedResult = testNode == null ? null : _model.TestResultManager.GetResultForTest(testNode.Id);

                _view.Header = e.TestItem.Name;
                UpdateDisplay();
            };

            // Events that arise in the view

            _view.SelectInTreeCommand.Execute += () =>
            {
                if (_view.SelectedTestId is string testId && _model.GetTestById(testId) is TestNode testNode)
                {
                    _isSelectingInTree = true;
                    try
                    {
                        _model.ActiveTestItem = testNode;
                    }
                    finally
                    {
                        _isSelectingInTree = false;
                    }
                }
            };

            _view.SplitterPositionChanged += (object? sender, EventArgs e) =>
            {
                _model.Settings.Gui.ErrorDisplay.SplitterPosition = _view.SplitterPosition;
            };

            _view.SourceCodeSplitOrientationChanged += (object? sender, EventArgs e) =>
            {
                _settings.Gui.ErrorDisplay.SourceCodeSplitterOrientation = _view.SourceCodeSplitOrientation;
            };

            _view.SourceCodeSplitterDistanceChanged += (object? sender, EventArgs e) =>
            {
                if (_view.SourceCodeSplitOrientation == Orientation.Vertical)
                    _settings.Gui.ErrorDisplay.SourceCodeVerticalSplitterPosition = _view.SourceCodeSplitterDistance;
                else
                    _settings.Gui.ErrorDisplay.SourceCodeHorizontalSplitterPosition = _view.SourceCodeSplitterDistance;
            };

            _view.SourceCodeDisplayChanged += (object? sender, EventArgs e) =>
            {
                _settings.Gui.ErrorDisplay.SourceCodeDisplay = _view.SourceCodeDisplay;
            };
        }

        private void OnNewResult(ResultNode resultNode)
        {
            if (resultNode.Name == _selectedItem?.Name)
            {
                _selectedResult = resultNode;
                UpdateDisplay();
            }
        }

        private void UpdateDisplay()
        {
            ClearDisplay();

            if (_selectedResult != null)
            {
                AddResults(_selectedItem as TestNode, _selectedResult);
            }

            InitializeTestResultSubView();
            InitializeTestOutputSubView();
        }

        /// <summary>
        /// Adds the node's own errors and the errors of all its descendants to the detail list
        /// </summary>
        private void AddResults(TestNode? testNode, ResultNode resultNode)
        {
            AddResultsForNode(resultNode);

            if (testNode is not {IsSuite: true})
                return;

            foreach (TestNode child in testNode.Children)
            {
                ResultNode? childResult = _model.TestResultManager.GetResultForTest(child.Id);
                if (childResult != null)
                    AddResults(child, childResult);
            }
        }

        private void AddResultsForNode(ResultNode resultNode)
        {
            if ((resultNode.Status != TestStatus.Failed && resultNode.Status != TestStatus.Warning) ||
                resultNode.Site == FailureSite.Parent)
                return;

            string testName = resultNode.FullName;

            if (resultNode.IsSuite && resultNode.Site == FailureSite.SetUp)
                testName += " (TestFixtureSetUp)";

            if (resultNode.Assertions.Count > 0)
                foreach (var assertion in resultNode.Assertions)
                    AddResult(resultNode, testName, assertion);
            else if (resultNode.TestCount == 1)
                // Suites with children only report the general message "One or more child tests had errors"; their children are listed separately
                AddResult(resultNode);
        }

        private void ClearDisplay()
        {
            _view.Clear();
            _testSubViewPresenter.Clear();
        }

        private void AddResult(ResultNode resultNode, string testName, AssertionResult assertion)
        {
            string status = assertion.Status;
            if (string.IsNullOrEmpty(status))
                status = GetStatusDisplay(resultNode);
            _view.AddResult(status, testName, IndentMessage(assertion.Message), assertion.StackTrace, resultNode.Id);
        }

        private void AddResult(ResultNode resultNode)
        {
            _view.AddResult(GetStatusDisplay(resultNode), resultNode.FullName, IndentMessage(resultNode.Message), resultNode.StackTrace, resultNode.Id);
        }

        private string GetStatusDisplay(ResultNode resultNode)
        {
            string status = resultNode.Outcome.Label;
            if (string.IsNullOrEmpty(status))
                status = resultNode.Status.ToString();
            return status;
        }

        private string? IndentMessage(string? message)
        {
            return message == null ? null : message.StartsWith("  ") ? message : "  " + message;
        }

        private void InitializeTestResultSubView()
        {
            _testSubViewPresenter.Update(_selectedItem!);
        }

        private void InitializeTestOutputSubView()
        {
            string? testOutput = (_selectedResult != null) ? _selectedResult.Xml.SelectSingleNode("output")?.InnerText : null;
            _view.TestOutputSubView.Output = testOutput ?? string.Empty;
            _view.TestOutputSubView.SetVisibility(!string.IsNullOrEmpty(testOutput));
        }
    }
}
