using System.Collections.Generic;
using UnityEngine;

namespace LighthouseExtends.TextTable.Editor
{
    /// <summary>
    /// Gives the TextTable window access to one kind of component that shows a text of the table.
    /// The package that owns the component implements this in its editor assembly, so TextTable does not depend on that package.
    /// The window creates every implementation by itself. It needs a constructor without parameters.
    /// </summary>
    public interface ITextKeyComponentProvider
    {
        /// <summary>
        /// Returns the components of the GameObject and all of its children, inactive ones included.
        /// </summary>
        IEnumerable<Component> FindComponents(GameObject root);

        string GetTextKey(Component component);

        void SetTextKey(Component component, string textKey);

        /// <summary>
        /// Returns the text that the component shows in the editor, where no key is resolved.
        /// </summary>
        string GetPlaceholderText(Component component);
    }
}
