// ***********************************************************************
// Copyright (c) Charlie Poole and TestCentric contributors.
// Licensed under the MIT License. See LICENSE file in root directory.
// ***********************************************************************

using System;
using System.Collections;
using System.Collections.Generic;
using TestCentric.Gui.Controls;
using TestCentric.Gui.Elements;

using System.Windows.Forms;

namespace TestCentric.Gui.Views
{
    public delegate void TreeNodeActionHandler(TreeNode treeNode);
    public delegate void MultipleTreeNodeActionHandler(IList<TreeNode> treeNodes);

    // Interface used for testing
    public interface ITestTreeView : IView
    {
        event TreeNodeActionHandler TreeNodeMouseHover;
        TipWindow TipWindow { get; }

        // Events
        event TreeNodeActionHandler SelectedNodeChanged;
        event TreeNodeActionHandler AfterCheck;
        event TreeNodeActionHandler TreeNodeDoubleClick;
        event EventHandler ContextMenuOpening;

        // Commands
        ICommand RunContextCommand { get; }
        ICommand DebugContextCommand { get; }
        ICommand ClearResultsContextCommand { get; }
        IToolStripMenu ActiveConfiguration { get; }
        IChecked ShowCheckBoxes { get; }
        IChecked ShowTestDuration { get; }
        ISelection SortCommand { get; }
        ISelection SortDirectionCommand { get; }

        ICommand ExpandAllCommand { get; }
        ICommand CollapseAllCommand { get; }
        ICommand CollapseToFixturesCommand { get; }
        ICommand ViewAsXmlCommand { get; }
        ICommand RemoveTestPackageCommand { get; }
        IKeyCommand TreeViewDeleteKeyCommand { get; }
        IKeyCommand NextFailureKeyCommand { get; }
        IKeyCommand PreviousFailureKeyCommand { get; }

        // Tree Properties
        ContextMenuStrip TreeContextMenu { get; }

        bool CheckBoxes { get; set; }

        OutcomeImageSet OutcomeImages { set; }
        int VisibleNodeCount { get; }
        TreeNode? TopNode { get; set; }

        TestCentricTreeView TreeView { get; }
        TreeNodeCollection Nodes { get; }
        TreeNode? ContextNode { get; }
        TreeNode? SelectedNode { get; set; }
        IList<TreeNode> CheckedNodes { get; }

        // Test Filter related properties / methods
        IMultiSelection OutcomeFilter { get; }

        IChanged TextFilter { get; }

        ICategoryFilterSelection CategoryFilter { get; }

        ICommand ResetFilterCommand { get; }

        void SetTestFilterVisibility(bool visible);

        void EnableTestFilter(bool enable);

        // Tree-related Methods
        void Clear();
        void Add(TreeNode treeNode);
        void ExpandAll();
        void CollapseAll();

        void Sort();
        void Sort(IComparer comparer);
        void SetImageIndex(TreeNode treeNode, int imageIndex, bool applyToParents=false);

        /// <summary>
        /// Invoke a delegate if necessary, otherwise just call it
        /// </summary>
        void InvokeIfRequired(MethodInvoker _delegate);
    }
}
