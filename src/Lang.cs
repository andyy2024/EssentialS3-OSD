using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Win32;

namespace EssentialS3Osd
{
    /// <summary>
    /// Texts of the app. The code uses the English text and <see cref="T"/> gives it in the current language.
    /// To add a language: add it to Names and Codes, add its dictionary, and add it to installer\setup.iss.
    /// </summary>
    static class Lang
    {
        public static readonly string[] Names = { "English", "Español" };
        public static readonly string[] Codes = { "en", "es" };

        /// <summary>Code of the language in use.</summary>
        public static string Current = "en";

        /// <summary>Texts missing from the current language are shown in English.</summary>
        public static string T(string english)
        {
            string text;
            return Current == "es" && Spanish.TryGetValue(english, out text) ? text : english;
        }

        public static string T(string english, params object[] values)
        {
            return string.Format(T(english), values);
        }

        public static string[] All(string[] english)
        {
            return Array.ConvertAll(english, s => T(s));
        }

        /// <summary>Uses a language code or, with "auto", the language picked in the installer or else the one in Windows.</summary>
        public static void Use(string setting)
        {
            Current = Known(setting) ?? Known(Installed(Registry.CurrentUser)) ?? Known(Installed(Registry.LocalMachine))
                   ?? Known(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) ?? "en";
        }

        static string Known(string code)
        {
            return Array.Find(Codes, c => c.Equals(code, StringComparison.OrdinalIgnoreCase));
        }

        static string Installed(RegistryKey root)
        {
            using (var key = root.OpenSubKey(@"Software\EssentialS3-OSD"))
                return key == null ? null : key.GetValue("Language") as string;
        }

        static readonly Dictionary<string, string> Spanish = new Dictionary<string, string>
        {
            // Tray menu
            { "Switch screen", "Cambiar de pantalla" },
            { "Monitor controls...", "Controles del monitor..." },
            { "Show {0}", "Mostrar {0}" },
            { "Show {0} (this PC)", "Mostrar {0} (este PC)" },
            { "This PC is on {0}", "Este PC está en {0}" },
            { "unknown", "entrada desconocida" },
            { "input {0}", "entrada {0}" },
            { "Start with Windows", "Iniciar con Windows" },
            { "Language", "Idioma" },
            { "Settings...", "Configuración..." },
            { "Uninstall...", "Desinstalar..." },
            { "Exit", "Salir" },

            // Tray messages
            { "Monitor Control Panel is running", "Monitor Control Panel está en marcha" },
            { "Click this icon or press {0} to switch the monitor to the other PC.", "Haz clic en este icono o pulsa {0} para pasar el monitor al otro PC." },
            { "The monitor isn't answering. Make sure DDC/CI is turned on in the monitor's menu.", "El monitor no responde. Comprueba que DDC/CI esté activado en el menú del monitor." },
            { "The monitor didn't accept the switch to {0}.", "El monitor no aceptó el cambio a {0}." },
            { "Couldn't understand the hotkey \"{0}\". Change it under Settings.", "El atajo \"{0}\" no es válido. Cámbialo en Configuración." },
            { "The hotkey {0} is already used by another program. Change it under Settings.", "Otro programa ya usa el atajo {0}. Cámbialo en Configuración." },
            { "showing this PC ({0})", "mostrando este PC ({0})" },
            { "showing the other PC ({0})", "mostrando el otro PC ({0})" },
            { "the monitor isn't answering", "el monitor no responde" },

            // Panel
            { "Switch", "Cambiar" },
            { "Switch to {0}", "Cambiar a {0}" },
            { "Bring the screen here", "Traer la pantalla a este PC" },
            { "Reading the monitor...", "Leyendo el monitor..." },
            { "The monitor isn't answering", "El monitor no responde" },
            { "Showing this PC", "Mostrando este PC" },
            { "Showing the other PC", "Mostrando el otro PC" },
            { "Tip: {0} switches from anywhere", "Consejo: {0} cambia desde cualquier lugar" },
            { "Not available", "No disponible" },
            { "Locked", "Bloqueado" },
            { "Locked by Eye Saver", "Descanso ojos activo" },
            { "Locked by Save Energy", "Ahorro de energía activo" },
            { "Mode {0}", "Modo {0}" },

            // Picture settings, named like in the monitor's menu
            { "Picture mode", "Modo imagen" },
            { "Brightness", "Brillo" },
            { "Contrast", "Contraste" },
            { "Sharpness", "Nitidez" },
            { "Eye Saver", "Descanso ojos" },
            { "Color tone", "Tono color" },
            { "Advanced: white balance, screen ratio", "Avanzado: balance de blancos, formato" },
            { "Screen ratio", "Formato de pantalla" },
            { "Entertain", "Entretenimiento" },
            { "Graphic", "Gráficos" },
            { "Game Standard", "Juego estándar" },
            { "Sports", "Deportes" },
            { "Custom", "Personalizado" },
            { "Dynamic", "Dinámico" },
            { "Standard", "Estándar" },
            { "Movie", "Película" },
            { "Cool", "Frío" },
            { "Warm 1", "Cálido 1" },
            { "Warm 2", "Cálido 2" },
            { "Off", "No" },
            { "Low", "Bajo" },
            { "High", "Alto" },
            { "Wide", "Panorámico" },

            // Monitor info
            { "Monitor info", "Información del monitor" },
            { "Model", "Modelo" },
            { "Resolution", "Resolución" },
            { "Control chip", "Chip de control" },
            { "DDC/CI version", "Versión DDC/CI" },
            { "CRT (shadow mask)", "CRT (máscara de sombra)" },
            { "CRT (aperture grill)", "CRT (rejilla de apertura)" },
            { "LCD (active matrix)", "LCD (matriz activa)" },
            { "Not reported", "Sin datos" },
            { "Unknown ({0})", "Desconocido ({0})" },

            // Theme
            { "Theme and color", "Tema y color" },
            { "Same as Windows", "Igual que Windows" },
            { "Light", "Claro" },
            { "Dark", "Oscuro" },
            { "Blue", "Azul" },
            { "Purple", "Morado" },
            { "Pink", "Rosa" },
            { "Red", "Rojo" },
            { "Orange", "Naranja" },
            { "Green", "Verde" },
        };
    }
}
