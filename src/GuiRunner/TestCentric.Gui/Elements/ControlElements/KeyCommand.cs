// ***********************************************************************
// Copyright (c) Charlie Poole and TestCentric contributors.
// Licensed under the MIT License. See LICENSE file in root directory.
// ***********************************************************************

using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace TestCentric.Gui.Elements
{
    /// <summary>
    /// This class is responsible to handle key events of a control
    /// </summary>
    public class KeyCommand : IKeyCommand
    {
        public event CommandHandler? KeyUp;
        public event CommandHandler? KeyDown;

        private IEnumerable<Keys> _upKeys;
        private IEnumerable<Keys> _downKeys;
        private Keys? _modifiers;

        public KeyCommand(Control control, IEnumerable<Keys>? upkeys, IEnumerable<Keys>? downkeys, Keys? modifiers = null)
        {
            _upKeys = upkeys ?? new List<Keys>();
            _downKeys = downkeys ?? new List<Keys>();
            _modifiers = modifiers;

            control.KeyUp += OnKeyUp;
            control.KeyDown += OnKeyDown;
        }

        private void OnKeyUp(object? sender, KeyEventArgs e)
        {
            if (_upKeys.Contains(e.KeyCode) && ModifiersMatch(e))
                KeyUp?.Invoke();
        }

        private void OnKeyDown(object? sender, KeyEventArgs e)
        {
            if (_downKeys.Contains(e.KeyCode) && ModifiersMatch(e))
                KeyDown?.Invoke();
        }

        // When no modifiers are specified, any modifier state is accepted
        private bool ModifiersMatch(KeyEventArgs e) => _modifiers == null || e.Modifiers == _modifiers;
    }
}
