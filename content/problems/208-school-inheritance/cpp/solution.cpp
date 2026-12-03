#include <string>
using namespace std;

class Person {
    string name;
    int age;
public:
    Person(const string& name, int age) : name(name), age(age) {}

    string getName() const { return name; }
    int getAge() const { return age; }

    string introduce() const {
        return "Hi, I'm " + name + ", " + to_string(age) + " years old.";
    }

    void birthday() {
        age++;
    }
};

class Student : public Person {
    string course;
    int yearLevel = 0;
public:
    Student(const string& name, int age, const string& course, int yearLevel) : Person(name, age) {
        this->course = course;
        this->yearLevel = yearLevel;
    }

    string getCourse() const { return course; }
    int getYearLevel() const { return yearLevel; }

    string study() const {
        return getName() + " is studying " + course + ".";
    }

    bool promote() {
        if (yearLevel >= 4) return false;
        yearLevel++;
        return true;
    }
};

class Teacher : public Person {
    string subject;
public:
    Teacher(const string& name, int age, const string& subject) : Person(name, age) {
        this->subject = subject;
    }

    string getSubject() const { return subject; }

    string teach() const {
        return getName() + " teaches " + subject + ".";
    }
};
