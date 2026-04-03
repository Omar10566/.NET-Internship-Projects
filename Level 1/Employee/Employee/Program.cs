using System;

namespace CodvedaTask2
{
    // 1. ENCAPSULATION & ACCESS MODIFIERS
    // Using access modifiers like public, private, and protected to control visibility.
    public class Employee
    {
        // Private fields (hidden from the outside world)
        private string name;
        private double salary;

        // Public properties to access and update the private fields safely
        public string Name
        {
            get { return name; }
            set { name = value; }
        }

        public double Salary
        {
            get { return salary; }
            protected set { salary = value; } // protected means derived classes can still modify it
        }

        // 2. CONSTRUCTORS
        // Initializing the object when it is created
        public Employee(string name, double salary)
        {
            Name = name;
            Salary = salary;
        }

        // 3. POLYMORPHISM (Part 1)
        // The 'virtual' keyword allows derived classes to override this method
        public virtual void Work()
        {
            Console.WriteLine($"{Name} is working on general coding tasks.");
        }
    }

    // 4. INHERITANCE
    // Manager inherits from the base Employee class
    public class Manager : Employee
    {
        // Additional property specific to a Manager
        public int TeamSize { get; set; }

        // Using the 'base' keyword to call the constructor of the parent class
        public Manager(string name, double salary, int teamSize) : base(name, salary)
        {
            TeamSize = teamSize;
        }

        // 5. POLYMORPHISM (Part 2)
        // Overriding the base method to provide a specific implementation for the Manager
        public override void Work()
        {
            Console.WriteLine($"{Name} is managing a team of {TeamSize} developers.");
        }
    }

    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("--- Codveda Level 1: C# Basics & OOP ---");

            // Creating objects using constructors
            Employee standardEmployee = new Employee("Alice", 50000);
            Manager teamManager = new Manager("Bob", 85000, 5);

            // Demonstrating Polymorphism
            // Storing both objects in an array of the base type 'Employee'
            Employee[] companyRoster = { standardEmployee, teamManager };

            Console.WriteLine("\n--- Daily Task Status ---");
            foreach (var person in companyRoster)
            {
                // At runtime, C# knows which specific Work() method to call
                person.Work();
            }

            Console.WriteLine("\nPress any key to exit...");
            Console.ReadKey();
        }
    }
}