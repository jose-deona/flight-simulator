using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace FlightSimulator.Web
{
    /// <summary>
    /// What is different when the game runs inside a web page: the page cannot be closed by the game, the
    /// browser gives the mouse back whenever the player presses Esc, and the clipboard is the browser's.
    /// Everywhere else <see cref="IsPage"/> is false and the rest does what a normal program does.
    /// </summary>
    public static class Browser
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        /// <summary>True when the game is a web page.</summary>
        public const bool IsPage = true;

        [DllImport("__Internal")]
        private static extern void BrowserCopy(string text);

        [DllImport("__Internal")]
        private static extern int BrowserHoldsMouse();

        // By default Unity goes on saying that the mouse is locked after the browser has let it go.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void FollowTheMouse()
        {
            WebGLInput.stickyCursorLock = false;
        }
#else
        /// <summary>True when the game is a web page.</summary>
        public const bool IsPage = false;
#endif

        /// <summary>
        /// Asks for the mouse again when the browser refused it, which it does for a second after Esc. Unity
        /// takes the mouse for locked anyway and would not ask by itself. Call it on a click: a browser only
        /// listens then.
        /// </summary>
        public static void AskForMouseAgain()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (Cursor.lockState == CursorLockMode.Locked && BrowserHoldsMouse() == 0)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.lockState = CursorLockMode.Locked;
            }
#endif
        }

        /// <summary>Puts <paramref name="text"/> on the clipboard, to paste it in another program.</summary>
        public static void Copy(string text)
        {
            GUIUtility.systemCopyBuffer = text;
#if UNITY_WEBGL && !UNITY_EDITOR
            BrowserCopy(text);
#endif
        }
    }
}
