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
        // TODO
        return "";
    }

    public void birthday() {
        // TODO
    }
}

class Student extends Person {
    private String course;
    private int yearLevel;

    public Student(String name, int age, String course, int yearLevel) {
        super(name, age);
        // TODO: store only what a Person doesn't already have
    }

    public String getCourse() { return course; }
    public int getYearLevel() { return yearLevel; }

    public String study() {
        // TODO: name is private in Person: use getName()
        return "";
    }

    public boolean promote() {
        // TODO
        return false;
    }
}

class Teacher extends Person {
    private String subject;

    public Teacher(String name, int age, String subject) {
        super(name, age);
        // TODO
    }

    public String getSubject() { return subject; }

    public String teach() {
        // TODO
        return "";
    }
}
