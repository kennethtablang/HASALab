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
        return $"Hi, I'm {Name}, {Age} years old.";
    }

    public void Birthday()
    {
        Age++;
    }
}

public class Student : Person
{
    public string Course { get; }
    public int YearLevel { get; private set; }

    public Student(string name, int age, string course, int yearLevel) : base(name, age)
    {
        Course = course;
        YearLevel = yearLevel;
    }

    public string Study()
    {
        return $"{Name} is studying {Course}.";
    }

    public bool Promote()
    {
        if (YearLevel >= 4) return false;
        YearLevel++;
        return true;
    }
}

public class Teacher : Person
{
    public string Subject { get; }

    public Teacher(string name, int age, string subject) : base(name, age)
    {
        Subject = subject;
    }

    public string Teach()
    {
        return $"{Name} teaches {Subject}.";
    }
}
