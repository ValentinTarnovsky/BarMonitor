using BarMonitor.Monitor;

namespace BarMonitor.Ui
{
    /// <summary>Every Spanish text the user can see. Neutral phrasing, real accents, plain hyphens only.</summary>
    public static class Strings
    {
        // Metrics
        public const string Cpu = "CPU";
        public const string Memory = "Memoria";
        public const string Gpu = "GPU";
        public const string GigabytesFormat = "{0:0.0} de {1:0.0} GB";
        public const string GpuUnavailable = "Sin datos de la GPU";

        // Panel
        public const string PanelTitle = "Consumo";
        public const string LastMinute = "Último minuto";
        public const string LastSecondsFormat = "Últimos {0} segundos";
        public const string LastMinutesFormat = "Últimos {0} minutos";
        public const string ShowInBar = "Mostrar en la barra";
        public const string RefreshEvery = "Actualizar cada";
        public const string HighlightHigh = "Resaltar en color el consumo alto";
        public const string Autostart = "Iniciar con Windows";
        public const string OpenTaskManager = "Abrir el Administrador de tareas";

        // Tray menu
        public const string MenuOpen = "Ver consumo";
        public const string MenuExit = "Salir";

        public static string Name(Metric metric)
        {
            switch (metric)
            {
                case Metric.Cpu: return Cpu;
                case Metric.Memory: return Memory;
                default: return Gpu;
            }
        }
    }
}
