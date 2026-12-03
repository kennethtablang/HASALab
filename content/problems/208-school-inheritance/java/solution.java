public class Person {
    private final String name;
    private int age;

    public Person(String name, int age) {
        this.name = name;
        this.age = age;
    }

    public String getName() { return name; }
    public int getAge() { return age; }

    public String introduce() {
        return "Hi, I'm " + name + ", " + age + " years old.";
    }

    public void birthday() {
        age++;
    }
}

class Student extends Person {
    private String course;
    private int yearLevel;

    public Student(String name, int age, String course, int yearLevel) {
        super(name, age);
        this.course = course;
        this.yearLevel = yearLevel;
    }

    public String getCourse() { return course; }
    public int getYearLevel() { return yearLevel; }

    public String study() {
        return getName() + " is studying " + course + ".";
    }

    public boolean promote() {
        if (yearLevel >= 4) return false;
        yearLevel++;
        return true;
    }
}

class Teacher extends Person {
    private String subject;

    public Teacher(String name, int age, String subject) {
        super(name, age);
        this.subject = subject;
    }

    public String getSubject() { return subject; }

    public String teach() {
        return getName() + " teaches " + subject + ".";
    }
}
