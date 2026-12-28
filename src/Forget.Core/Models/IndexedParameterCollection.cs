using System.Collections;
using System.Data;


namespace Forget.Core.Models
{
    internal sealed class IndexedParameterCollection : IDataParameterCollection
    {
        private readonly IDataParameterCollection _parameters;
        private readonly HashSet<string> _names;

        public int Count => _parameters.Count;
        public bool IsFixedSize => _parameters.IsFixedSize;
        public bool IsReadOnly => _parameters.IsReadOnly;
        public bool IsSynchronized => _parameters.IsSynchronized;
        public object SyncRoot => _parameters.SyncRoot;

        public object? this[int index]
        {
            get => _parameters[index];
            set => _parameters[index] = value;
        }

        public object this[string parameterName]
        {
            get => _parameters[parameterName];
            set => _parameters[parameterName] = value;
        }

        public IndexedParameterCollection(IDataParameterCollection parameters)
        {
            _parameters = parameters;
            _names = new(StringComparer.OrdinalIgnoreCase);
        }

        public int Add(object? value)
        {
            if (value is IDataParameter parameter)
                _names.Add(parameter.ParameterName);

            return _parameters.Add(value);
        }

        public void Clear()
        {
            _names.Clear();
            _parameters.Clear();
        }

        public bool Contains(object? value)
        {
            return _parameters.Contains(value);
        }

        public bool Contains(string parameterName)
        {
            return _names.Contains(parameterName) && _parameters.Contains(parameterName);
        }

        public void CopyTo(Array array, int index)
        {
            _parameters.CopyTo(array, index);
        }

        public IEnumerator GetEnumerator()
        {
            return _parameters.GetEnumerator();
        }

        public int IndexOf(object? value)
        {
            return _parameters.IndexOf(value);
        }

        public int IndexOf(string parameterName)
        {
            return _parameters.IndexOf(parameterName);
        }

        public void Insert(int index, object? value)
        {
            if (value is IDataParameter parameter)
                _names.Add(parameter.ParameterName);

            _parameters.Insert(index, value);
        }

        public void Remove(object? value)
        {
            _parameters.Remove(value);
        }

        public void RemoveAt(int index)
        {
            _parameters.RemoveAt(index);
        }

        public void RemoveAt(string parameterName)
        {
            _parameters.RemoveAt(parameterName);
        }
    }
}
