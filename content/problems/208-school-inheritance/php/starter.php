<?php
class Person
{
    private string $name;
    private int $age;

    public function __construct(string $name, int $age)
    {
        $this->name = $name;
        $this->age = $age;
    }

    public function getName(): string { return $this->name; }
    public function getAge(): int { return $this->age; }

    public function introduce(): string
    {
        // TODO
        return "";
    }

    public function birthday(): void
    {
        // TODO
    }
}

class Student extends Person
{
    private string $course = "";
    private int $yearLevel = 0;

    public function __construct(string $name, int $age, string $course, int $yearLevel)
    {
        parent::__construct($name, $age);
        // TODO: store only what a Person doesn't already have
    }

    public function getCourse(): string { return $this->course; }
    public function getYearLevel(): int { return $this->yearLevel; }

    public function study(): string
    {
        // TODO: $name is private in Person: use getName()
        return "";
    }

    public function promote(): bool
    {
        // TODO
        return false;
    }
}

class Teacher extends Person
{
    private string $subject = "";

    public function __construct(string $name, int $age, string $subject)
    {
        parent::__construct($name, $age);
        // TODO
    }

    public function getSubject(): string { return $this->subject; }

    public function teach(): string
    {
        // TODO
        return "";
    }
}
