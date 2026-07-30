namespace TrussPlacer.Models
{
    internal class ModelView<T>
    {
        public T Model { get; }

        public string Name { get; }

        public ModelView(T model, string name)
        {
            Model = model;
            Name = name;
        }

        public override string ToString()
        {
            return Name;
        }
    }
}
