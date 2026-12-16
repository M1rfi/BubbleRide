using System;
using System.IO.MemoryMappedFiles;
using System.Threading;

namespace _2DOF
{
    /// <summary>
    /// Этот класс используется для отправки данных
    /// </summary>
    public sealed class SendingData
    {
        /// <summary>
        /// Время ожидания между отправками данных.
        /// В миллисекундах.
        /// </summary>
        public const int WAIT_TIME = 20;

        /// <summary>
        /// Данные телеметрии объекта.
        /// </summary>
        public readonly ObjectTelemetryData ObjectTelemetryData = new();

        private const string MAP_NAME = "2DOFMemoryDataGrabber";
        private Thread _thread;
        private readonly ManualResetEvent _stop = new(false);
        public Exception Error { get; private set; }

        /// <summary>
        /// Запуск отправки данных.
        /// </summary>
        public void SendingStart()
        {
            if (_thread != null && _thread.IsAlive) return;
            _stop.Reset();
            Error = null;
            _thread = new Thread(HandlerData) { IsBackground = true, Name = "BubbleRide telemetry" };
            _thread.Start();
        }

        /// <summary>
        /// Остановка отправки данных.
        /// </summary>
        public void SendingStop()
        {
            _stop.Set();
            if (_thread != null && _thread != Thread.CurrentThread) _thread.Join(1000);
            _thread = null;
        }

        private void HandlerData()
        {
            try
            {
                // Six doubles occupy 48 bytes, not six bytes.
                const int capacity = sizeof(double) * 6;
                using var memoryMappedFile = MemoryMappedFile.CreateOrOpen(MAP_NAME, capacity);
                using var accessor = memoryMappedFile.CreateViewAccessor(0, capacity);
                do
                {
                    var sample = ObjectTelemetryData.DataArray;
                    accessor.WriteArray(0, sample, 0, sample.Length);
                } while (!_stop.WaitOne(WAIT_TIME));

                // A reader can keep the map open after the game stops publishing.
                var neutral = new double[6];
                accessor.WriteArray(0, neutral, 0, neutral.Length);
            }
            catch (Exception error) { Error = error; }
        }
    }
}
