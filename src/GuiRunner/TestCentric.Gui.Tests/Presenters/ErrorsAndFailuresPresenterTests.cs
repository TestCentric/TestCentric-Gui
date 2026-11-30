// ***********************************************************************
// Copyright (c) Charlie Poole and TestCentric contributors.
// Licensed under the MIT License. See LICENSE file in root directory.
// ***********************************************************************

using System.Windows.Forms;
using NSubstitute;
using NUnit.Framework;
using TestCentric.Gui.Elements;

namespace TestCentric.Gui.Presenters
{
    using Model;
    using Views;

    public class ErrorsAndFailuresPresenterTests : PresenterTestBase<IErrorsAndFailuresView>
    {
        private static readonly TestNode FAKE_TEST_RUN = new TestNode("<test-run id='1' testcasecount='1234'/>");
        ITestResultSubViewPresenter _testResultPresenter = null!;

        [SetUp]
        public void CreatePresenter()
        {
            _testResultPresenter = Substitute.For<ITestResultSubViewPresenter>();
            new ErrorsAndFailuresPresenter(_view, _model, _testResultPresenter);
        }

        [Test]
        public void WhenTestIsLoaded_DisplayIsCleared()
        {
            FireTestLoadedEvent(FAKE_TEST_RUN);

            _view.Received().Clear();
        }

        [Test]
        public void WhenTestIsUnloaded_DisplayIsCleared()
        {
            FireTestUnloadedEvent();

            _view.Received().Clear();
        }

        [Test]
        public void WhenTestRunStarts_DisplayIsCleared()
        {
            FireRunStartingEvent(1234);

            _view.Received().Clear();
        }

        [TestCase("Passed", FailureSite.Test, false)]
        [TestCase("Failed", FailureSite.Test, true)]
        [TestCase("Failed", FailureSite.SetUp, true)]
        [TestCase("Failed", FailureSite.TearDown, true)]
        [TestCase("Failed", FailureSite.Parent, false)]
        [TestCase("Failed:Error", FailureSite.Test, true)]
        [TestCase("Failed:Invalid", FailureSite.Test, true)]
        [TestCase("Failed:Cancelled", FailureSite.Test, true)]
        [TestCase("Warning", FailureSite.Test, true)]
        [TestCase("Warning", FailureSite.SetUp, true)]
        [TestCase("Warning", FailureSite.TearDown, true)]
        [TestCase("Warning", FailureSite.Parent, false)]
        [TestCase("Skipped", FailureSite.Test, false)]
        [TestCase("Skipped:Ignored", FailureSite.Test, false)]
        [TestCase("Inconclusive", FailureSite.Test, false)]
        public void WhenTestCaseFinishes_FailuresAndErrorsAreDisplayed(string resultState, FailureSite site, bool shouldDisplay)
        {
            var testNode = new TestNode("<test-case id='0' name='MyTest' />");
            _model.Events.SelectedItemChanged += Raise.Event<TestItemEventHandler>(new TestItemEventArgs(testNode));

            FireTestFinishedEvent("MyTest", resultState, site);

            VerifyDisplay(shouldDisplay);
        }

        [TestCase("Passed", FailureSite.Test, false)]
        [TestCase("Failed", FailureSite.Parent, false)]
        [TestCase("Failed", FailureSite.SetUp, true)]
        [TestCase("Failed", FailureSite.TearDown, true)]
        [TestCase("Failed", FailureSite.Child, true)]
        [TestCase("Failed", FailureSite.Test, true)]
        [TestCase("Failed:Error", FailureSite.Test, true)]
        [TestCase("Failed:Invalid", FailureSite.Test, true)]
        [TestCase("Failed:Cancelled", FailureSite.Test, true)]
        [TestCase("Warning", FailureSite.Test, true)]
        [TestCase("Warning", FailureSite.SetUp, true)]
        [TestCase("Warning", FailureSite.TearDown, true)]
        [TestCase("Warning", FailureSite.Parent, false)]
        [TestCase("Warning", FailureSite.Child, true)]
        [TestCase("Skipped", FailureSite.Test, false)]
        [TestCase("Skipped:Ignored", FailureSite.Test, false)]
        [TestCase("Inconclusive", FailureSite.Test, false)]
        public void WhenTestSuiteFinishes_FailuresAndErrorsAreDisplayed(string resultState, FailureSite site, bool shouldDisplay)
        {
            var testNode = new TestNode("<test-case id='0' name='MyTest'  />");
            _model.Events.SelectedItemChanged += Raise.Event<TestItemEventHandler>(new TestItemEventArgs(testNode));

            FireSuiteFinishedEvent("MyTest", resultState, site, 1);

            VerifyDisplay(shouldDisplay);
        }

        [TestCase(1, true)]
        [TestCase(2, false)]
        public void WhenTestSuiteFinishes_WithFailures_TestCount_FailuresAndErrorsAreDisplayed(int testCount, bool shouldDisplay)
        {
            var testNode = new TestNode("<test-case id='0' name='MyTest'  />");
            _model.Events.SelectedItemChanged += Raise.Event<TestItemEventHandler>(new TestItemEventArgs(testNode));

            FireSuiteFinishedEvent("MyTest", "Failed", FailureSite.Test, testCount);

            VerifyDisplay(shouldDisplay);
        }

        [Test]
        public void WhenTestSuiteIsSelected_AllAssertionsFromDescendantsTestCases_AreAddedToListBox()
        {
            var suite = new TestNode("<test-suite id='1' name='Fixture' type='TestFixture'> <test-case id='2' name='MyTest'/></test-suite>");
            var resultManager = Substitute.For<ITestResultManager>();
            _model.TestResultManager.Returns(resultManager);

            resultManager.GetResultForTest("1").Returns(new ResultNode("<test-suite id='1' name='Fixture' type='TestFixture' result='Failed' site='Child' testcasecount='1'/>"));
            resultManager.GetResultForTest("2").Returns(new ResultNode(
                "<test-case id='2' name='MyTest' fullname='MyTest' result='Failed' site='Test'>" +
                "<assertions>" +
                "<assertion result='Failed'><message>First failure</message><stack-trace>First stack trace</stack-trace></assertion>" +
                "<assertion result='Warning'><message>Second failure</message><stack-trace>Second stack trace</stack-trace></assertion>" +
                "</assertions>" +
                "</test-case>"));

            _model.Events.SelectedItemChanged += Raise.Event<TestItemEventHandler>(new TestItemEventArgs(suite));

            _view.Received(1).AddResult("Failed", "MyTest", "  First failure", "First stack trace", "2");
            _view.Received(1).AddResult("Warning", "MyTest", "  Second failure", "Second stack trace", "2");
        }

        [Test]
        public void WhenTestCaseIsSelected_AllAssertions_AreAddedToListBox()
        {
            var testNode = new TestNode("<test-case id='1' name='MyTest' />");
            var resultManager = Substitute.For<ITestResultManager>();
            _model.TestResultManager.Returns(resultManager);
            resultManager.GetResultForTest("1").Returns(new ResultNode(
                "<test-case id='1' name='MyTest' fullname='MyTest' result='Failed' site='Test'>" +
                "<assertions>" +
                "<assertion result='Failed'><message>First failure</message><stack-trace>First stack trace</stack-trace></assertion>" +
                "<assertion result='Warning'><message>Second failure</message><stack-trace>Second stack trace</stack-trace></assertion>" +
                "</assertions>" +
                "</test-case>"));

            _model.Events.SelectedItemChanged += Raise.Event<TestItemEventHandler>(new TestItemEventArgs(testNode));

            _view.Received(1).AddResult("Failed", "MyTest", "  First failure", "First stack trace", "1");
            _view.Received(1).AddResult("Warning", "MyTest", "  Second failure", "Second stack trace", "1");
        }

        [Test]
        public void WhenSelectInTreeIsExecuted_ActiveItemIsSetWithoutReplacingTheList()
        {
            var testNode = new TestNode("<test-case id='42' name='Test'/>");
            _view.SelectedTestId.Returns("42");
            _model.GetTestById("42").Returns(testNode);
            _model.When(m => m.ActiveTestItem = Arg.Any<ITestItem>())
                .Do(c => _model.Events.SelectedItemChanged += Raise.Event<TestItemEventHandler>(new TestItemEventArgs(testNode)));
            _view.ClearReceivedCalls();

            _view.SelectInTreeCommand.Execute += Raise.Event<CommandHandler>();

            _model.Received().ActiveTestItem = testNode;
            _view.DidNotReceive().Clear();
        }


        [Test]
        public void WhenPresenterIsCreated_SplitterPositionIsSet()
        {
            int split = _settings.Gui.ErrorDisplay.SplitterPosition;
            _view.Received().SplitterPosition = split;
        }

        [Test]
        public void WhenPresenterIsCreated_SourceCodeSplitterDistanceIsSet()
        {
            var orientation = _settings.Gui.ErrorDisplay.SourceCodeSplitterOrientation;
            var distance = orientation == Orientation.Vertical
                ? _settings.Gui.ErrorDisplay.SourceCodeVerticalSplitterPosition
                : _settings.Gui.ErrorDisplay.SourceCodeHorizontalSplitterPosition;
            _view.Received().SourceCodeSplitterDistance = distance;
        }

        [Test]
        public void WhenPresenterIsCreated_SourceCodeSplitOrientationIsSet()
        {
            var orientation = _settings.Gui.ErrorDisplay.SourceCodeSplitterOrientation;
            _view.Received().SourceCodeSplitOrientation = orientation;
        }

        [Test]
        public void WhenPresenterIsCreated_SourceCodeDisplayIsSet()
        {
            bool enabled = _settings.Gui.ErrorDisplay.SourceCodeDisplay;
            _view.Received().SourceCodeDisplay = enabled;
        }

        [Test]
        public void WhenPresenterIsCreated_EnableToolTipsIsSet()
        {
            bool enabled = _settings.Gui.ErrorDisplay.ToolTipsEnabled;
            _view.Received().EnableToolTips = enabled;
        }

        [Test]
        public void WhenUserChangesSplitterPosition_SettingIsUpdated()
        {
            _view.SplitterPosition = 1234;
            _view.SplitterPositionChanged += Raise.Event<System.EventHandler>(this, new System.EventArgs());

            Assert.That(_settings.Gui.ErrorDisplay.SplitterPosition, Is.EqualTo(1234));
        }

        [Test]
        public void WhenUserChangesSourceCodeSplitOrientation_SettingIsUpdated()
        {
            var orientation = _settings.Gui.ErrorDisplay.SourceCodeSplitterOrientation == Orientation.Vertical
                ? Orientation.Horizontal
                : Orientation.Vertical;

            _view.SourceCodeSplitOrientation = orientation;
            _view.SourceCodeSplitOrientationChanged += Raise.Event<System.EventHandler>(this, new System.EventArgs());

            Assert.That(_settings.Gui.ErrorDisplay.SourceCodeSplitterOrientation, Is.EqualTo(orientation));
        }

        [Test]
        public void WhenUserChangesSourceCodeHorizontalSplitterDistance_SettingIsUpdated()
        {
            _view.SourceCodeSplitOrientation.Returns(Orientation.Horizontal);
            _view.SourceCodeSplitterDistance.Returns(0.35f);
            _view.SourceCodeSplitterDistanceChanged += Raise.Event<System.EventHandler>(this, new System.EventArgs());

            Assert.That(_settings.Gui.ErrorDisplay.SourceCodeHorizontalSplitterPosition, Is.EqualTo(0.35f));
        }

        [Test]
        public void WhenUserChangesSourceCodeVerticalSplitterDistance_SettingIsUpdated()
        {
            _view.SourceCodeSplitOrientation.Returns(Orientation.Vertical);
            _view.SourceCodeSplitterDistance.Returns(0.5f);
            _view.SourceCodeSplitterDistanceChanged += Raise.Event<System.EventHandler>(this, new System.EventArgs());

            Assert.That(_settings.Gui.ErrorDisplay.SourceCodeVerticalSplitterPosition, Is.EqualTo(0.5f));
        }

        [Test]
        public void WhenUserChangesSourceCodeDisplay_SettingIsUpdated()
        {
            bool originalSetting = _settings.Gui.ErrorDisplay.SourceCodeDisplay;
            bool newSetting = !originalSetting;

            _view.SourceCodeDisplay.Returns(newSetting);
            _view.SourceCodeDisplayChanged += Raise.Event<System.EventHandler>(this, new System.EventArgs());

            Assert.That(_settings.Gui.ErrorDisplay.SourceCodeDisplay, Is.EqualTo(newSetting));
        }

        [Test]
        public void WhenSelectedItemChanged_ToTestItem_TestResultSubView_IsUpdated()
        {
            ITestItem testItem = Substitute.For<ITestItem>();

            _model.Events.SelectedItemChanged += Raise.Event<TestItemEventHandler>(new TestItemEventArgs(testItem));

            _testResultPresenter.Received().Update(testItem);
        }

        [Test]
        public void WhenSelectedItemChanged_ToTestNode_TestResultSubView_IsUpdated()
        {
            TestNode testItem = FAKE_TEST_RUN;
            var resultNode = new ResultNode($"<test-case id='1' name='TestA'/>");
            _model.TestResultManager.GetResultForTest("1").Returns(resultNode);

            _model.Events.SelectedItemChanged += Raise.Event<TestItemEventHandler>(new TestItemEventArgs(testItem));

            _testResultPresenter.Received().Update(testItem);
        }

        [Test]
        public void WhenTestCaseFinishes_ForSelectedNode_TestResultSubView_IsUpdated()
        {
            // Arrange
            TestNode testItem = new TestNode("<test-case id='1' name='TestA' />");
            var resultNode = new ResultNode($"<test-case id='1' name='TestA' />");
            _model.TestResultManager.GetResultForTest("1").Returns(resultNode);
            _model.Events.SelectedItemChanged += Raise.Event<TestItemEventHandler>(new TestItemEventArgs(testItem));
            _testResultPresenter.ClearReceivedCalls();

            // Act
            FireTestFinishedEvent(resultNode);

            // Assert
            _testResultPresenter.Received().Update(testItem);
        }

        [Test]
        public void WhenTestCaseFinishes_ForDifferentSelectedNode_TestResultSubView_IsNotUpdated()
        {
            // Arrange
            TestNode testItem = new TestNode("<test-case id='1' name='TestA' />");
            var resultNode = new ResultNode($"<test-case id='1' name='TestB' />");
            _model.TestResultManager.GetResultForTest("1").Returns(resultNode);
            _model.Events.SelectedItemChanged += Raise.Event<TestItemEventHandler>(new TestItemEventArgs(testItem));
            _testResultPresenter.ClearReceivedCalls();

            // Act
            FireTestFinishedEvent(resultNode);

            // Assert
            _testResultPresenter.DidNotReceiveWithAnyArgs().Update(null!);
        }

        [Test]
        public void WhenTestCaseFinishes_TestContainsOutput_OutputView_IsVisible()
        {
            var testNode = new TestNode($"<test-case id='1' name='1'>  </test-case>");
            _model.Events.SelectedItemChanged += Raise.Event<TestItemEventHandler>(new TestItemEventArgs(testNode));

            var resultNode = new ResultNode($"<test-case id='1' name='1'> <output>Hello world</output> </test-case>");
            FireTestFinishedEvent(resultNode);

            _view.TestOutputSubView.Received().SetVisibility(true);
        }

        [Test]
        public void WhenTestCaseFinishes_TestContainsNoOutput_OutputView_IsHidden()
        {
            var testNode = new TestNode($"<test-case id='1' name='1'>  </test-case>");
            _model.Events.SelectedItemChanged += Raise.Event<TestItemEventHandler>(new TestItemEventArgs(testNode));

            var resultNode = new ResultNode(testNode.Xml);
            FireTestFinishedEvent(resultNode);

            _view.TestOutputSubView.Received().SetVisibility(false);
        }

        [Test]
        public void WhenTestCaseFinishes_TestContainsOutput_OutputView_ShowsOutput()
        {
            var testNode = new TestNode($"<test-case id='1' name='1'>  </test-case>");
            _model.Events.SelectedItemChanged += Raise.Event<TestItemEventHandler>(new TestItemEventArgs(testNode));

            var resultNode = new ResultNode($"<test-case id='1' name='1'> <output>Hello world</output> </test-case>");
            FireTestFinishedEvent(resultNode);

            _view.TestOutputSubView.Received().Output = "Hello world";
        }

        [Test]
        public void WhenTestRunFinishes_SelectedNodeIsGroup_TestResultSubView_IsUpdated()
        {
            // Arrange
            TestNode testItem = new TestNode("<test-case id='1' name='TestA' />");
            var resultNode = new ResultNode($"<test-case id='1' name='TestA' />");
            _model.TestResultManager.GetResultForTest("1").Returns(resultNode);

            TestGroup testGroup = new TestGroup("TestGroup");
            testGroup.TestNodes.Add(testItem);
            _model.Events.SelectedItemChanged += Raise.Event<TestItemEventHandler>(new TestItemEventArgs(testGroup));
            _testResultPresenter.ClearReceivedCalls();

            // Act
            FireRunFinishedEvent(resultNode);

            // Assert
            _testResultPresenter.Received().Update(testGroup);
        }

        [Test]
        public void WhenTestRunFinishes_SelectedNodeIsTestNode_TestResultSubView_IsNotUpdated()
        {
            // Arrange
            TestNode testItem = new TestNode("<test-case id='1' name='TestA' />");
            var resultNode = new ResultNode($"<test-case id='1' name='TestA' />");
            _model.TestResultManager.GetResultForTest("1").Returns(resultNode);
            _model.Events.SelectedItemChanged += Raise.Event<TestItemEventHandler>(new TestItemEventArgs(testItem));
            _testResultPresenter.ClearReceivedCalls();

            // Act
            FireRunFinishedEvent(resultNode);

            // Assert
            _testResultPresenter.DidNotReceiveWithAnyArgs().Update(testItem);
        }



        private void VerifyDisplay(bool shouldDisplay)
        {
            // NOTE: We only verify that something was sent, not the content
            if (shouldDisplay)
                _view.Received().AddResult(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
            else
                _view.DidNotReceiveWithAnyArgs().AddResult(null!, null!, null!, null!, null!);
        }
    }
}
