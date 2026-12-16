using UnityEngine;

namespace _2DOF
{
    /// <summary>
    /// Данные телеметрии объекта.
    /// </summary>
    public class ObjectTelemetryData
    {
        private readonly object _sampleLock = new();
        private Vector3 _angles;
        private Vector3 _velocity;

        public Vector3 Angles
        {
            get { lock (_sampleLock) return _angles; }
            set { lock (_sampleLock) _angles = value; }
        }

        public Vector3 Velocity
        {
            get { lock (_sampleLock) return _velocity; }
            set { lock (_sampleLock) _velocity = value; }
        }

        public double[] DataArray
        {
            get
            {
                lock (_sampleLock)
                    return new[] { (double)_angles.x, _angles.y, _angles.z, _velocity.x, _velocity.y, _velocity.z };
            }
        }

        public void SetSample(Vector3 angles, Vector3 velocity)
        {
            lock (_sampleLock)
            {
                _angles = angles;
                _velocity = velocity;
            }
        }

        public void Reset() => SetSample(Vector3.zero, Vector3.zero);

        /// <summary>
        /// Преобразование в строку.
        /// </summary>
        public override string ToString() => $"Angles: {Angles}, Velocity: {Velocity}";
    }
}
