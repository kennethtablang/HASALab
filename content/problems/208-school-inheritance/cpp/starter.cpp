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
        // TODO
        return "";
    }

    void birthday() {
        // TODO
    }
};

class Student : public Person {
    string course;
    int yearLevel = 0;
public:
    Student(const string& name, int age, const string& course, int yearLevel) : Person(name, age) {
        // TODO: store only what a Person doesn't already have
    }

    string getCourse() const { return course; }
    int getYearLevel() const { return yearLevel; }

    string study() const {
        // TODO: name is private in Person: use getName()
        return "";
    }

    bool promote() {
        // TODO
        return false;
    }
};

class Teacher : public Person {
    string subject;
public:
    Teacher(const string& name, int age, const string& subject) : Person(name, age) {
        // TODO
    }

    string getSubject() const { return subject; }

    string teach() const {
        // TODO
        return "";
    }
};
