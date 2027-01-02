using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// What stands behind a computer's Security program besides the Password minigame: an account with its login and what is inside it. With a
    /// gate set (<see cref="PasswordApp.Gate"/>) the program shows the login, and the minigame becomes the way to crack it.
    /// </summary>
    public interface ISecurityGate
    {
        /// <summary>The window's size while there is a gate.</summary>
        Vector2 WindowSize { get; }

        /// <summary>True once the account is open: then the program never shows the minigame again.</summary>
        bool LoggedIn { get; }

        /// <summary>Draws the login, or the account once logged in, into the program's empty window.</summary>
        void Show(RectTransform content, DesktopTheme theme, PasswordApp program);

        /// <summary>The minigame was won: the account opens without its password.</summary>
        void Cracked();

        /// <summary>The window closed or the player left the computer: stop listening to the keyboard.</summary>
        void Hidden();
    }
}
