// ***********************************************************************
// Copyright (c) Charlie Poole and TestCentric contributors.
// Licensed under the MIT License. See LICENSE file in root directory.
// ***********************************************************************

using System;
using System.Collections;
using System.Drawing;
using System.Windows.Forms;
using NUnit;
using NUnit.UiException.Controls;
using TestCentric.Gui.Elements;

namespace TestCentric.Gui.Views
{
    using System.ComponentModel;
    using Controls;

    /// <summary>
    /// Summary description for ErrorDisplay.
    /// </summary>
    public partial class ErrorsAndFailuresView : UserControlView, IErrorsAndFailuresView
    {
        static Logger log = InternalTrace.GetLogger("ErrorsAndFailureView");

        private const int ITEM_MARGIN = 2;

        private int _hoverIndex = -1;
        private Timer? _hoverTimer;
        private TipWindow? _tipWindow;

        #region Construction and Disposal

        public ErrorsAndFailuresView()
        {
            // This call is required by the Windows.Forms Form Designer.
            InitializeComponent();

            sourceCode = new SourceCodeDisplay();
            errorBrowser.RegisterDisplay(sourceCode);
            errorBrowser.RegisterDisplay(stackTraceDisplay);

            sourceCode.SplitOrientationChanged += (s, e) =>
            {
                SourceCodeSplitOrientationChanged?.Invoke(this, new EventArgs());
            };

            sourceCode.SplitterDistanceChanged += (s, e) =>
            {
                SourceCodeSplitterDistanceChanged?.Invoke(this, new EventArgs());
            };

            errorBrowser.StackTraceDisplayChanged += (s, e) =>
            {
                SourceCodeDisplayChanged?.Invoke(this, new EventArgs());
            };

            flowLayoutPanel.Layout += FlowLayoutPanel_Layout;

            SelectInTreeCommand = new CommandMenuElement(selectInTreeMenuItem);
        }

        #endregion

        #region IErrorsAndFailuresView Members

        public event EventHandler? SplitterPositionChanged;
        public event EventHandler? SourceCodeSplitterDistanceChanged;
        public event EventHandler? SourceCodeSplitOrientationChanged;
        public event EventHandler? SourceCodeDisplayChanged;
        public ICommand SelectInTreeCommand { get; }

        public string? SelectedTestId => (detailList.SelectedItem as TestResultItem)?.TestId;

        public ITestResultSubView TestResultSubView => testResultSubView;

        public ITestOutputSubView TestOutputSubView => testOutputSubView;

        [DefaultValue("Test name")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public string Header
        {
            get { return header.Text; }
            set { InvokeIfRequired(() => header.Text = value); }
        }

        [DefaultValue(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool EnableToolTips { get; set; }

        [DefaultValue(128)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int SplitterPosition
        {
            get { return tabSplitter.SplitPosition; }
            set
            {
                if (value >= tabSplitter.MinSize && value < ClientSize.Height)
                    InvokeIfRequired(() =>
                    {
                        tabSplitter.SplitPosition = value;
                    });
            }
        }

        [DefaultValue(0.5f)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public float SourceCodeSplitterDistance
        {
            get { return sourceCode.SplitterDistance; }
            set
            {
                InvokeIfRequired(() =>
                {
                    sourceCode.SplitterDistance = value;
                });
            }
        }

        [DefaultValue(Orientation.Vertical)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Orientation SourceCodeSplitOrientation
        {
            get { return sourceCode.SplitOrientation; }
            set
            {
                InvokeIfRequired(() =>
                {
                    sourceCode.SplitOrientation = value;
                });
            }

        }

        [DefaultValue(true)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool SourceCodeDisplay
        {
            get { return errorBrowser.SelectedDisplay == sourceCode; }
            set
            {
                InvokeIfRequired(() =>
                {
                    if (value)
                        errorBrowser.SelectedDisplay = sourceCode;
                    else
                        errorBrowser.SelectedDisplay = stackTraceDisplay;
                });
            }
        }

        public void Clear()
        {
            InvokeIfRequired(() =>
            {
                detailList.Items.Clear();
                detailList.ContextMenuStrip = null;
                errorBrowser.StackTraceSource = "";

                panel1.Visible = false;
            });
        }

        public void AddResult(string status, string testName, string? message, string? stackTrace, string testId)
        {
            InvokeIfRequired(() =>
            {
                InsertTestResultItem(new TestResultItem(status, testName, message, stackTrace, testId));
                panel1.Visible = true;
            });
        }

        #endregion

        #region DetailList Events
        /// <summary>
        /// When one of the detail failure items is selected, display
        /// the stack trace and set up the tool tip for that item.
        /// </summary>
        private void detailList_SelectedIndexChanged(object sender, System.EventArgs e)
        {
            if (detailList.SelectedItem is not TestResultItem resultItem)
                return;

            errorBrowser.StackTraceSource = resultItem.FilteredStackTrace ?? "";
            detailList.ContextMenuStrip = detailListContextMenuStrip;
        }

        private void detailList_MeasureItem(object sender, System.Windows.Forms.MeasureItemEventArgs e)
        {
            TestResultItem item = (TestResultItem)detailList.Items[e.Index];
            SizeF size = e.Graphics.MeasureString(item.ToString(), detailList.Font);
            e.ItemHeight = (int)size.Height + 2 * ITEM_MARGIN;
            e.ItemWidth = (int)size.Width;
            if (e.ItemWidth > detailList.HorizontalExtent)
                detailList.HorizontalExtent = e.ItemWidth;
        }

        private void detailList_DrawItem(object sender, System.Windows.Forms.DrawItemEventArgs e)
        {
            if (e.Index >= 0)
            {
                bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                Color backColor = selected ? SystemColors.Highlight
                    : e.Index % 2 == 0 ? SystemColors.Window
                    : BlendColors(SystemColors.Window, SystemColors.WindowText, 0.05f);

                // Fill the full row width, also beyond the item width when scrolled horizontally
                var rowBounds = new Rectangle(0, e.Bounds.Top, Math.Max(detailList.ClientSize.Width, detailList.HorizontalExtent), e.Bounds.Height);
                using (var backBrush = new SolidBrush(backColor))
                    e.Graphics.FillRectangle(backBrush, rowBounds);

                TestResultItem item = (TestResultItem)detailList.Items[e.Index];
                Brush brush = selected ? SystemBrushes.HighlightText : SystemBrushes.WindowText;
                e.Graphics.DrawString(item.ToString(), detailList.Font, brush, e.Bounds.Left, e.Bounds.Top + ITEM_MARGIN);
                e.DrawFocusRectangle();
            }
        }

        private static Color BlendColors(Color baseColor, Color overlay, float amount)
        {
            return Color.FromArgb(
                (int)(baseColor.R + (overlay.R - baseColor.R) * amount),
                (int)(baseColor.G + (overlay.G - baseColor.G) * amount),
                (int)(baseColor.B + (overlay.B - baseColor.B) * amount));
        }

        private void copyDetailMenuItem_Click(object sender, System.EventArgs e)
        {
            string? text = detailList.SelectedItem?.ToString();
            if (text != null)
                Clipboard.SetDataObject(text);
        }

        private void OnMouseHover(object? sender, System.EventArgs e)
        {
            if (_tipWindow != null) _tipWindow.Close();

            if (_hoverIndex >= 0 && _hoverIndex < detailList.Items.Count)
            {
                Graphics g = Graphics.FromHwnd(detailList.Handle);

                Rectangle itemRect = detailList.GetItemRectangle(_hoverIndex);
                string text = detailList.Items[_hoverIndex]?.ToString() ?? string.Empty;

                SizeF sizeNeeded = g.MeasureString(text, detailList.Font);
                bool expansionNeeded =
                    itemRect.Width < (int)sizeNeeded.Width ||
                    itemRect.Height < (int)sizeNeeded.Height;

                if (expansionNeeded)
                {
                    _tipWindow = new TipWindow(detailList, _hoverIndex)
                    {
                        ItemBounds = itemRect,
                        TipText = text,
                        Expansion = TipWindow.ExpansionStyle.Both,
                        Overlay = true,
                        WantClicks = true,
                        MouseLeaveDelay = 500,
                    };

                    _tipWindow.FormClosed += tipWindow_Closed;
                    _tipWindow.Show();
                }
            }
        }

        private void tipWindow_Closed(object? sender, System.EventArgs e)
        {
            _tipWindow = null;
            _hoverIndex = -1;
            ClearTimer();
        }

        private void detailList_MouseLeave(object sender, System.EventArgs e)
        {
            _hoverIndex = -1;
            ClearTimer();
        }

        private void detailList_MouseMove(object sender, System.Windows.Forms.MouseEventArgs e)
        {
            ClearTimer();

            _hoverIndex = detailList.IndexFromPoint(e.X, e.Y);

            if (_hoverIndex >= 0 && _hoverIndex < detailList.Items.Count)
            {
                // Workaround problem of IndexFromPoint returning an
                // index when mouse is over bottom part of list.
                Rectangle r = detailList.GetItemRectangle(_hoverIndex);
                if (e.Y > r.Bottom)
                    _hoverIndex = -1;
                else
                {
                    _hoverTimer = new Timer();
                    _hoverTimer.Interval = 800;
                    _hoverTimer.Tick += new EventHandler(OnMouseHover);
                    _hoverTimer.Start();
                }
            }
        }

        private void ClearTimer()
        {
            if (_hoverTimer != null)
            {
                _hoverTimer.Stop();
                _hoverTimer.Dispose();
            }
        }

        private void tabSplitter_SplitterMoved(object sender, SplitterEventArgs e)
        {
            SplitterPositionChanged?.Invoke(this, new EventArgs());
        }

        private void OnTestResultSubViewSizeChanged(object sender, EventArgs e)
        {
            // Content and Height of the test result view changed => Place panel1 beneath the result view
            panel1.Top = testResultSubView.Bottom + testResultSubView.Margin.Bottom + panel1.Margin.Top;
        }

        private void FlowLayoutPanel_Layout(object? sender, LayoutEventArgs e)
        {
            // Adjust width of all controls 
            var subViewWidth = flowLayoutPanel.ClientRectangle.Width - testResultSubView.Margin.Left - testResultSubView.Margin.Right;
            detailList.Width = subViewWidth;
            testOutputSubView.Width = subViewWidth;

            // Adjust height of detaillist view
            var subViewHeight = flowLayoutPanel.ClientRectangle.Height - 6;
            int outputViewHeight = testOutputSubView.Visible ? testOutputSubView.Height + testOutputSubView.Margin.Vertical : 0;
            detailList.Height = Math.Max(100, subViewHeight - outputViewHeight - detailList.Margin.Top);
        }

        #endregion

        #region Helper Methods

        private void InsertTestResultItem(TestResultItem item)
        {
            detailList.BeginUpdate();
            detailList.Items.Insert(detailList.Items.Count, item);
            detailList.SelectedIndex = 0;
            detailList.EndUpdate();
        }

        #endregion
    }
}
