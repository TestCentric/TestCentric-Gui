// ***********************************************************************
// Copyright (c) Charlie Poole and TestCentric contributors.
// Licensed under the MIT License. See LICENSE file in root directory.
// ***********************************************************************

using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace TestCentric.Gui.Presenters
{
    using System;
    using Model;
    using Model.Settings;
    using NUnit;
    using Views;

    /// <summary>
    /// DisplayStrategy is the abstract base for the various
    /// strategies used to display tests in the tree control.
    /// It works primarily as a traditional strategy, with methods
    /// called by the TreeViewPresenter, but may also function
    /// as a presenter in it's own right, since it is created 
    /// with references to the view and mode.
    /// 
    /// We currently support two different strategies:
    /// NunitTreeDisplay and TestListDisplay
    /// </summary>
    public abstract class DisplayStrategy : ITreeDisplayStrategy
    {
        protected ITestTreeView _view;
        protected ITestModel _model;
        protected IUserSettings _settings;
        protected TreeView _treeView;

        protected Dictionary<string, List<TreeNode>> _nodeIndex = new Dictionary<string, List<TreeNode>>();

        #region Construction and Initialization

        public DisplayStrategy(ITestTreeView view, ITestModel model)
        {
            _view = view;
            _treeView = view.TreeView;
            _model = model;
            _settings = _model.Settings;

            _view.SetTestFilterVisibility(_settings.Gui.TestTree.ShowFilter);
        }

        #endregion

        #region Properties

        public bool HasResults
        {
            get { return _model.HasResults; }
        }

        public abstract string StrategyID { get; }

        public abstract string Description { get; }

        internal ITreeConfiguration TreeConfiguration => _model.TreeConfiguration;

        #endregion

        #region Public Methods

        /// <summary>
        /// Load all tests into the tree, starting from a root TestNode.
        /// </summary>
        public virtual void OnTestLoaded(TestNode rootNode, VisualState? visualState)
        {
            ClearTree();

            AddTreeNodesToCollection(rootNode.Children, _view.Nodes);

            // Update tree state
            if (visualState != null)
                visualState.ApplyTo(_view.TreeView);
            else
                SetInitialExpansion();

            ApplyResultsToTree();

            _view.EnableTestFilter(true);
        }

        protected void AddTreeNodesToCollection(IEnumerable<TestNode> testNodes, TreeNodeCollection treeNodes)
        {
            foreach (var testNode in testNodes)
                AddTreeNodeToCollection(testNode, treeNodes);
        }

        protected void AddTreeNodeToCollection(TestNode testNode, TreeNodeCollection treeNodes)
        {
            if (ShowTreeNodeType(testNode) && testNode.FilteredOut)
            {
                var treeNode = MakeTreeNode(testNode, false);
                treeNodes.Add(treeNode);
                treeNodes = treeNode.Nodes;
            }

            AddTreeNodesToCollection(testNode.Children, treeNodes);
        }

        protected virtual void SetInitialExpansion() { }

        public abstract VisualState CreateVisualState();

        public void OnTestUnloaded()
        {
            ClearTree();
            _view.EnableTestFilter(false);
        }

        public virtual void OnTestStarting(TestNode testNode)
        {
            foreach (TreeNode treeNode in GetTreeNodesForTest(testNode))
                SetRunningImageIndex(treeNode);
        }

        public virtual void OnTestFinished(ResultNode result)
        {
            _view.InvokeIfRequired(() =>
            {
                int imageIndex = CalcImageIndex(result);

                foreach (TreeNode treeNode in GetTreeNodesForTest(result))
                    _view.SetImageIndex(treeNode, imageIndex);
            });
        }

        public virtual void OnTestRunStarting()
        {
            _view.InvokeIfRequired(() =>
            {
                UpdateTreeIconsOnRunStart(_view.Nodes);

                if (TreeConfiguration.NUnitTreeShowTestDuration)
                    UpdateTreeNodeNames();
            });
        }

        public virtual void OnTestRunFinished()
        {
            _view.InvokeIfRequired(() =>
            {
                if (_view.SortCommand.SelectedItem == TreeViewNodeComparer.Duration)
                    _view.Sort();

                if (TreeConfiguration.NUnitTreeShowTestDuration)
                    UpdateTreeNodeNames();

                ResetTestRunningIcons(_view.Nodes);
            });
        }

        // Called when either the display strategy or the grouping
        // changes. May need to distinguish these cases.
        public void Reload(bool applyVisualState = false)
        {
            Guard.OperationValid(_model.HasTests, "No project is currently loaded");

            TestNode testNode = _model.LoadedTests;
            if (testNode != null)
            {
                VisualState? visualState = applyVisualState ? CreateVisualState() : null;
                OnTestLoaded(testNode, visualState);
            }
        }

        public void SelectTestNode(TestNode testNode)
        {
            var treeNodes = GetTreeNodesForTest(testNode.Id);
            if (treeNodes.Count == 0 || (_view.SelectedNode != null && treeNodes.Contains(_view.SelectedNode)))
                return;

            treeNodes[0].EnsureVisible();
            _view.SelectedNode = treeNodes[0];
        }

        public void SelectNextFailedTest(bool forward)
        {
            if (_view.Nodes == null)
                return;

            var allNodes = new List<TreeNode>();
            CollectTreeNodes(_view.Nodes, allNodes);
            if (allNodes.Count == 0)
                return;

            int start = _view.SelectedNode != null ? allNodes.IndexOf(_view.SelectedNode) : -1;
            int step = forward ? 1 : -1;
            if (start < 0)
                start = forward ? -1 : allNodes.Count;

            // Search from the selected node and wrap around at the end of the tree
            for (int i = 1; i <= allNodes.Count; i++)
            {
                int index = ((start + step * i) % allNodes.Count + allNodes.Count) % allNodes.Count;
                var treeNode = allNodes[index];
                if (treeNode.Tag is TestNode { IsSuite: false } testNode)
                {
                    var result = GetResultForTest(testNode);
                    if (result?.Outcome.Status == TestStatus.Failed ||
                        result?.Outcome.Status == TestStatus.Warning)
                    {
                        treeNode.EnsureVisible();
                        _view.SelectedNode = treeNode;
                        return;
                    }
                }
            }
        }

        private static void CollectTreeNodes(TreeNodeCollection treeNodes, List<TreeNode> result)
        {
            foreach (TreeNode treeNode in treeNodes)
            {
                result.Add(treeNode);
                CollectTreeNodes(treeNode.Nodes, result);
            }
        }

        #endregion

        #region Helper Methods

        protected void ClearTree()
        {
            _view.Clear();
            _nodeIndex.Clear();
        }

        private TreeNode MakeTreeNode(TestNode testNode, bool recursive)
        {
            string treeNodeName = GetTreeNodeDisplayName(testNode);
            TreeNode treeNode = new TreeNode(treeNodeName);
            treeNode.Tag = testNode;
            treeNode.ImageIndex = treeNode.SelectedImageIndex = CalcImageIndex(testNode);

            AddTestNodeMapping(testNode, treeNode);

            if (recursive)
                foreach (TestNode childNode in testNode.Children)
                    treeNode.Nodes.Add(MakeTreeNode(childNode, true));

            return treeNode;
        }

        /// <summary>
        /// Check if a tree node type should be shown or omitted.
        /// </summary>
        protected abstract bool ShowTreeNodeType(TestNode testNode);

        protected void AddTestNodeMapping(TestNode testNode, TreeNode treeNode)
        {
            string id = testNode.Id;
            if (_nodeIndex.ContainsKey(id))
                _nodeIndex[id].Add(treeNode);
            else
                _nodeIndex.Add(id, new List<TreeNode> { treeNode });
        }

        public string GroupDisplayName(TestGroup group)
        {
            return $"{group.Name}{GetTreeNodeNameCountSuffix(group.TestNodes.Count())}";
        }

        private string GetTreeNodeNameCountSuffix(int count)
        {
            return $" ({count} " + (count == 1 ? "test)" : "tests)");
        }

        private string GetTreeNodeDisplayName(TestNode testNode)
        {
            string treeNodeName = testNode.Name;
            if (testNode.IsNamespace)
                treeNodeName = NamespaceNodeHelper.GetTreeNodeName(testNode);
            if (testNode.IsSuite)
                treeNodeName += GetTreeNodeNameCountSuffix(GetTestCount(testNode));

            // Check if test result is available for this node
            if (TreeConfiguration.NUnitTreeShowTestDuration)
            {
                ResultNode? result = testNode as ResultNode ?? _model.TestResultManager.GetResultForTest(testNode.Id);
                if (result != null)
                    treeNodeName += $" [{result.Duration:0.000}s]";
            }
            return treeNodeName;
        }

        private static int GetTestCount(TestNode testNode)
        {
            // If TestNode is filtered out (e.g. by outcome filter)
            if (!testNode.FilteredOut)
                return 0;

            // Check if the node is a test case
            if (!testNode.IsSuite)
                return 1;

            // Iterate through all child nodes
            return testNode.Children.Sum(GetTestCount);
        }

        /// <summary>
        /// Update all tree node names
        /// If setting 'ShowDuration' is active and test results are available, show test duration in tree node.
        /// </summary>
        public virtual void UpdateTreeNodeNames()
        {
            UpdateTreeNodeNames(_view.Nodes);
        }

        protected void UpdateTreeNodeNames(TreeNodeCollection nodes)
        {
            _treeView.BeginUpdate();
            foreach (TreeNode treeNode in nodes)
            {
                UpdateTreeNodeName(treeNode);
                UpdateTreeNodeNames(treeNode.Nodes);
            }
            _treeView.EndUpdate();
        }

        protected void UpdateTreeNodeName(TreeNode treeNode)
        {
            string treeNodeName = "";
            if (treeNode.Tag is TestNode testNode)
                treeNodeName = GetTreeNodeDisplayName(testNode);
            else if (treeNode.Tag is TestGroup testGroup)
            {
                treeNodeName = GroupDisplayName(testGroup);
                if (TreeConfiguration.NUnitTreeShowTestDuration && testGroup.Duration.HasValue)
                    treeNodeName += $" [{testGroup.Duration.Value:0.000}s]";
            }

            SetTreeNodeText(treeNode, treeNodeName);
        }

        protected virtual void SetTreeNodeText(TreeNode treeNode, string text)
        {
            _view.InvokeIfRequired(() => treeNode.Text = text);
        }

        private static int CalcImageIndex(TestNode testNode)
        {
            switch (testNode.RunState)
            {
                case RunState.Ignored:
                    return TestTreeView.IgnoredIndex;
                case RunState.NotRunnable:
                    return TestTreeView.FailureIndex;
                default:
                    return TestTreeView.InitIndex;
            }
        }

        public static int CalcImageIndex(ResultNode resultNode)
        {
            return CalcImageIndex(resultNode, resultNode.IsLatestRun);
        }

        public static int CalcImageIndex(ResultNode resultNode, bool latestRun)
        {
            return CalcImageIndex(resultNode.Outcome, latestRun);
        }

        public static int CalcImageIndex(ResultState resultState, bool latestRun)
        {
            switch (resultState.Status)
            {
                case TestStatus.Inconclusive:
                    return latestRun ? TestTreeView.InconclusiveIndex : TestTreeView.InconclusiveIndex_NotLatestRun;
                case TestStatus.Passed:
                    return latestRun ? TestTreeView.SuccessIndex : TestTreeView.SuccessIndex_NotLatestRun;
                case TestStatus.Failed:
                    return latestRun ? TestTreeView.FailureIndex : TestTreeView.FailureIndex_NotLatestRun;
                case TestStatus.Warning:
                    return latestRun ? TestTreeView.WarningIndex : TestTreeView.WarningIndex_NotLatestRun;
                case TestStatus.Skipped:
                default:
                    return resultState.Label == "Ignored"
                        ? latestRun ? TestTreeView.IgnoredIndex : TestTreeView.IgnoredIndex_NotLatestRun
                        : TestTreeView.SkippedIndex;
            }
        }

        /// <summary>
        /// Determine an image index for a tree node based on the results from all child tree nodes
        /// </summary>
        protected int CalcImageIndex(TreeNode treeNode)
        {
            int treeNodeImageIndex = TestTreeView.SkippedIndex;

            // Filter out child nodes that are not relevant for the calculation of the image index. 
            // If a mix of previous and latest results is present, the resulting image index should aggregate a result as a latest run
            List<TreeNode> childNodes = treeNode.Nodes.OfType<TreeNode>().Where(UseTreeNodeImageIndex).ToList();
            bool hasAnyResultFromLatestRun = childNodes.Any(child => IsResultFromLatestRun(child.ImageIndex));
            foreach (TreeNode child in childNodes)
            {
                int childImageIndex = hasAnyResultFromLatestRun ? MapImageIndexToLatestRun(child) : child.ImageIndex;
                treeNodeImageIndex = Math.Max(treeNodeImageIndex, childImageIndex);
            }

            return treeNodeImageIndex;
        }

        private bool IsResultFromLatestRun(int imageIndex)
        {
            return imageIndex >= TestTreeView.InconclusiveIndex && imageIndex <= TestTreeView.FailureIndex;
        }

        private int MapImageIndexToLatestRun(TreeNode treeNode)
        {
            return treeNode.ImageIndex switch
            {
                TestTreeView.SuccessIndex or TestTreeView.SuccessIndex_NotLatestRun => TestTreeView.SuccessIndex,
                TestTreeView.FailureIndex or TestTreeView.FailureIndex_NotLatestRun => TestTreeView.FailureIndex,
                TestTreeView.WarningIndex or TestTreeView.WarningIndex_NotLatestRun => TestTreeView.WarningIndex,
                TestTreeView.InconclusiveIndex or TestTreeView.InconclusiveIndex_NotLatestRun => TestTreeView.InconclusiveIndex,
                TestTreeView.IgnoredIndex or TestTreeView.IgnoredIndex_NotLatestRun => TestTreeView.IgnoredIndex,
                _ => TestTreeView.SkippedIndex,
            };
        }

        private bool UseTreeNodeImageIndex(TreeNode treeNode)
        {
            if (treeNode.Tag is TestGroup testGroup)
                return true;

            // Ignore TreeNodes that have a default image index, but were never executed (for example: ignored tests)
            if (treeNode.Tag is TestNode testNode)
                return _model.TestResultManager.GetResultForTest(testNode.Id) != null;

            return false;
        }

        protected void ApplyResultsToTree()
        {
            if (!_model.HasResults || _view.Nodes == null)
                return;

            foreach (TreeNode treeNode in _view.Nodes)
                ApplyResultsToTree(treeNode);
        }

        protected void ApplyResultsToTree(TreeNode treeNode)
        {
            foreach (TreeNode childNode in treeNode.Nodes)
                ApplyResultsToTree(childNode);

            // Use test results for treeNodes representing a test case directly. Test results from fixtures/assemblies might be inaccurate
            // if some filters are applied (e.g. outcome filter) and some test case nodes are currently not displayed in the tree.
            if (treeNode.Tag is TestNode testNode && !testNode.IsSuite)
            {
                ResultNode? resultNode = GetResultForTest(testNode);
                if (resultNode != null)
                    treeNode.ImageIndex = treeNode.SelectedImageIndex = CalcImageIndex(resultNode);
            }
            else
                _view.SetImageIndex(treeNode, CalcImageIndex(treeNode));
        }

        private void UpdateTreeIconsOnRunStart(TreeNodeCollection treeNodes)
        {
            foreach (TreeNode treeNode in treeNodes)
            {
                UpdateTreeIconsOnRunStart(treeNode.Nodes);

                bool anyChildNodeRunning = treeNode.Nodes.OfType<TreeNode>().Any(t => t.ImageIndex == TestTreeView.PendingIndex);
                int imageIndex = treeNode.ImageIndex;

                if (anyChildNodeRunning || treeNode.Tag is TestNode testNode && _model.IsInTestRun(testNode))
                    imageIndex = TestTreeView.PendingIndex;
                else
                {
                    imageIndex = UpdateTreeIconToPreviousRun(treeNode.ImageIndex);
                }

                _view.SetImageIndex(treeNode, imageIndex);
            }
        }

        private void SetRunningImageIndex(TreeNode treeNode)
        {
            // Test execution is starting for the tree node, so set the image index to "Running" 
            // The exact type of the “running” image index is determined by the strictest image index of all child nodes
            int imageIndex = TestTreeView.RunningIndex;
            foreach (TreeNode childNode in treeNode.Nodes)
                imageIndex = Math.Max(imageIndex, GetRunningImageIndex(childNode));

            _view.SetImageIndex(treeNode, imageIndex, false);

            // Determine image index for parent nodes as well
            if (treeNode.Parent != null)
                SetRunningImageIndex(treeNode.Parent);
        }

        /// <summary>
        /// Map the image index of a tree node to the corresponding "running" image index
        /// </summary>
        private int GetRunningImageIndex(TreeNode treeNode)
        {
            // Testcase tree nodes might get an ImageIndex by default without any test run: Ignored or NotRunnable for example
            // Such kind of nodes should not add their ImageIndex to the calculation of the "running" image index.
            if (treeNode.Tag is TestNode { IsSuite: false } testNode && _model.TestResultManager.GetResultForTest(testNode.Id) == null)
                return TestTreeView.RunningIndex;

            switch (treeNode.ImageIndex)
            {
                case TestTreeView.SuccessIndex:
                case TestTreeView.SuccessIndex_NotLatestRun:
                case TestTreeView.RunningIndex_Success:
                    return TestTreeView.RunningIndex_Success;
                case TestTreeView.FailureIndex:
                case TestTreeView.FailureIndex_NotLatestRun:
                case TestTreeView.RunningIndex_Failure:
                    return TestTreeView.RunningIndex_Failure;
                case TestTreeView.WarningIndex:
                case TestTreeView.WarningIndex_NotLatestRun:
                case TestTreeView.RunningIndex_Warning:
                    return TestTreeView.RunningIndex_Warning;
                case TestTreeView.IgnoredIndex:
                case TestTreeView.IgnoredIndex_NotLatestRun:
                case TestTreeView.RunningIndex_Ignored:
                    return TestTreeView.RunningIndex_Ignored;
                default:
                    return TestTreeView.RunningIndex;
            }
        }

        private int UpdateTreeIconToPreviousRun(int imageIndex)
        {
            switch (imageIndex)
            {
                case TestTreeView.InconclusiveIndex:
                    return TestTreeView.InconclusiveIndex_NotLatestRun;
                case TestTreeView.SuccessIndex:
                    return TestTreeView.SuccessIndex_NotLatestRun;
                case TestTreeView.WarningIndex:
                    return TestTreeView.WarningIndex_NotLatestRun;
                case TestTreeView.FailureIndex:
                    return TestTreeView.FailureIndex_NotLatestRun;
                case TestTreeView.IgnoredIndex:
                    return TestTreeView.IgnoredIndex_NotLatestRun;
            }
            return imageIndex;
        }

        protected void ResetTestRunningIcons(TreeNodeCollection treeNodes)
        {
            // Update all running icons to their corresponding non-running icons (required for TestList view)
            foreach (TreeNode treeNode in treeNodes)
            {
                switch (treeNode.ImageIndex)
                {
                    case TestTreeView.RunningIndex_Success:
                        _view.SetImageIndex(treeNode, TestTreeView.SuccessIndex);
                        break;
                    case TestTreeView.RunningIndex_Failure:
                        _view.SetImageIndex(treeNode, TestTreeView.FailureIndex);
                        break;
                    case TestTreeView.RunningIndex_Warning:
                        _view.SetImageIndex(treeNode, TestTreeView.WarningIndex);
                        break;
                    case TestTreeView.RunningIndex_Ignored:
                        _view.SetImageIndex(treeNode, TestTreeView.IgnoredIndex);
                        break;
                    case TestTreeView.PendingIndex:
                    case TestTreeView.RunningIndex:
                        _view.SetImageIndex(treeNode, TestTreeView.SkippedIndex);
                        break;
                }

                ResetTestRunningIcons(treeNode.Nodes);
            }
        }

        public void CollapseToFixtures()
        {
            _treeView.BeginUpdate();

            if (_view.Nodes != null) // Null when mocked
                foreach (TreeNode treeNode in _view.Nodes)
                    CollapseToFixtures(treeNode);

            _treeView.EndUpdate();
        }

        protected void CollapseToFixtures(TreeNode treeNode)
        {
            TestNode? testNode = treeNode.Tag as TestNode;

            if (testNode != null && testNode.Type == "TestFixture")
                treeNode.Collapse();
            else if (testNode == null || testNode.IsSuite)
            {
                treeNode.Expand();
                foreach (TreeNode child in treeNode.Nodes)
                    CollapseToFixtures(child);
            }
        }

        public List<TreeNode> GetTreeNodesForTest(TestNode testNode)
        {
            return GetTreeNodesForTest(testNode.Id);
        }

        public List<TreeNode> GetTreeNodesForTest(string id)
        {
            List<TreeNode>? treeNodes;
            if (!_nodeIndex.TryGetValue(id, out treeNodes))
                treeNodes = new List<TreeNode>();

            return treeNodes;
        }

        /// <summary>
        /// Removes one tree node from the tree
        /// </summary>
        public void RemoveTreeNode(TreeNode treeNode)
        {
            string testId = (treeNode.Tag as TestNode)?.Id ?? (treeNode.Tag as TestGroup)?.RootTestNode?.Id ?? string.Empty;
            if (!string.IsNullOrEmpty(testId) && _nodeIndex.TryGetValue(testId, out List<TreeNode>? treeNodeList))
                treeNodeList.Remove(treeNode);

            treeNode.Remove();
        }

        public ResultNode? GetResultForTest(TestNode testNode)
        {
            return _model.TestResultManager.GetResultForTest(testNode.Id);
        }

        #endregion
    }
}
