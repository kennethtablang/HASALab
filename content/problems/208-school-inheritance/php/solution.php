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
        return "Hi, I'm {$this->name}, {$this->age} years old.";
    }

    public function birthday(): void
    {
        $this->age++;
    }
}

class Student extends Person
{
    private string $course = "";
    private int $yearLevel = 0;

    public function __construct(string $name, int $age, string $course, int $yearLevel)
    {
        parent::__construct($name, $age);
        $this->course = $course;
        $this->yearLevel = $yearLevel;
    }

    public function getCourse(): string { return $this->course; }
    public function getYearLevel(): int { return $this->yearLevel; }

    public function study(): string
    {
        return $this->getName() . " is studying {$this->course}.";
    }

    public function promote(): bool
    {
        if ($this->yearLevel >= 4) return false;
        $this->yearLevel++;
        return true;
    }
}

class Teacher extends Person
{
    private string $subject = "";

    public function __construct(string $name, int $age, string $subject)
    {
        parent::__construct($name, $age);
        $this->subject = $subject;
    }

    public function getSubject(): string { return $this->subject; }

    public function teach(): string
    {
        return $this->getName() . " teaches {$this->subject}.";
    }
}
