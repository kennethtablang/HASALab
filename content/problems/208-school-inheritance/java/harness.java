public class Main {
    public static void main(String[] args) throws java.io.IOException {
        java.io.BufferedReader in = new java.io.BufferedReader(new java.io.InputStreamReader(System.in));
        int q = Integer.parseInt(in.readLine().trim());
        java.util.List<Person> people = new java.util.ArrayList<>();
        for (int i = 0; i < q; i++) {
            String line = in.readLine();
            int sp = line.indexOf(' ');
            String kind = sp < 0 ? line : line.substring(0, sp);
            String[] f = sp < 0 ? new String[0] : line.substring(sp + 1).split("\\|");
            switch (kind) {
                case "person" -> {
                    Person p = new Person(f[0], Integer.parseInt(f[1]));
                    people.add(p);
                    System.out.println(p.introduce());
                }
                case "student" -> {
                    Student s = new Student(f[0], Integer.parseInt(f[1]), f[2], Integer.parseInt(f[3]));
                    people.add(s);
                    System.out.println(s.introduce());
                    System.out.println(s.study());
                }
                case "teacher" -> {
                    Teacher t = new Teacher(f[0], Integer.parseInt(f[1]), f[2]);
                    people.add(t);
                    System.out.println(t.introduce());
                    System.out.println(t.teach());
                }
                case "promote" -> {
                    Student s = (Student) people.get(Integer.parseInt(f[0]) - 1);
                    System.out.println(s.promote() ? s.getName() + " is now in year " + s.getYearLevel() : s.getName() + " is ready to graduate");
                }
                case "birthday" -> {
                    StringBuilder sb = new StringBuilder("Ages: ");
                    for (int k = 0; k < people.size(); k++) {
                        Person p = people.get(k);
                        p.birthday();
                        sb.append(k == 0 ? "" : ", ").append(p.getName()).append(' ').append(p.getAge());
                    }
                    System.out.println(sb);
                }
            }
        }
    }
}
