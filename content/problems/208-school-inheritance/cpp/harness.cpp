#include <deque>
#include <iostream>
#include <string>
#include <vector>

int main() {
    std::string line;
    std::getline(std::cin, line);
    int q = std::stoi(line);
    std::deque<Person> persons;
    std::deque<Student> students;
    std::deque<Teacher> teachers;
    std::vector<Person*> people;
    std::vector<Student*> studentAt;
    for (int i = 0; i < q; i++) {
        std::getline(std::cin, line);
        size_t sp = line.find(' ');
        std::string kind = line.substr(0, sp);
        std::string rest = sp == std::string::npos ? "" : line.substr(sp + 1);
        std::vector<std::string> f;
        for (size_t start = 0;;) {
            size_t bar = rest.find('|', start);
            f.push_back(rest.substr(start, bar - start));
            if (bar == std::string::npos) break;
            start = bar + 1;
        }
        if (kind == "person") {
            persons.emplace_back(f[0], std::stoi(f[1]));
            people.push_back(&persons.back());
            studentAt.push_back(nullptr);
            std::cout << persons.back().introduce() << "\n";
        } else if (kind == "student") {
            students.emplace_back(f[0], std::stoi(f[1]), f[2], std::stoi(f[3]));
            people.push_back(&students.back());
            studentAt.push_back(&students.back());
            std::cout << students.back().introduce() << "\n" << students.back().study() << "\n";
        } else if (kind == "teacher") {
            teachers.emplace_back(f[0], std::stoi(f[1]), f[2]);
            people.push_back(&teachers.back());
            studentAt.push_back(nullptr);
            std::cout << teachers.back().introduce() << "\n" << teachers.back().teach() << "\n";
        } else if (kind == "promote") {
            Student* s = studentAt[std::stoi(rest) - 1];
            if (s->promote()) std::cout << s->getName() << " is now in year " << s->getYearLevel() << "\n";
            else std::cout << s->getName() << " is ready to graduate\n";
        } else if (kind == "birthday") {
            std::cout << "Ages: ";
            for (size_t k = 0; k < people.size(); k++) {
                people[k]->birthday();
                std::cout << (k ? ", " : "") << people[k]->getName() << " " << people[k]->getAge();
            }
            std::cout << "\n";
        }
    }
}
