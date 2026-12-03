public class Person
{
    public string Name { get; }
    public int Age { get; private set; }

    public Person(string name, int age)
    {
        Name = name;
        Age = age;
    }

    public string Introduce()
    {
        // TODO
        return "";
    }

    public void Birthday()
    {
        // TODO
    }
}

public class Student : Person
{
    public string Course { get; }
    public int YearLevel { get; private set; }

    public Student(string name, int age, string course, int yearLevel) : base(name, age)
    {
        // TODO: store only what a Person doesn't already have
        Course = "";
    }

    public string Study()
    {
        // TODO
        return "";
    }

    public bool Promote()
    {
        // TODO
        return false;
    }
}

public class Teacher : Person
{
    public string Subject { get; }

    public Teacher(string name, int age, string subject) : base(name, age)
    {
        // TODO
        Subject = "";
    }

    public string Teach()
    {
        // TODO
        return "";
    }
}
