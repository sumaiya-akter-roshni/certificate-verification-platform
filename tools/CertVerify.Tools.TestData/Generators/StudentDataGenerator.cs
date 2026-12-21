
using Bogus;
using CertVerify.Tools.TestData.Models;

namespace CertVerify.Tools.TestData.Generators;

public class StudentDataGenerator
{
    private static readonly string[] FirstNames =
    {
        "Araf", "Nabila", "Fahim", "Maliha", "Zarif",
        "Rumana", "Sajid", "Ishrat", "Adnan", "Farzana"
    };

    private static readonly string[] LastNames =
    {
        "Ahmed", "Akter", "Islam", "Rahman", "Hossain",
        "Khan", "Chowdhury", "Hasan"
    };

    private static readonly string[] Districts =
    {
        "Dhaka", "Chattogram", "Rajshahi", "Khulna",
        "Sylhet", "Barishal", "Rangpur", "Mymensingh"
    };

    private static readonly string[] Groups =
    {
        "Science", "Humanities", "BusinessStudies"
    };

    private readonly Faker _faker = new();

    public string GenerateName()
    {
        return $"{_faker.PickRandom(FirstNames)} {_faker.PickRandom(LastNames)}";
    }

    public string GenerateDistrict()
    {
        return _faker.PickRandom(Districts);
    }

    public StudentRecord GenerateStudent(int index, int currentYear)
    {
        int passingYear = _faker.Random.Int(2015, currentYear);
        int age = _faker.Random.Int(14, 20);

        DateTime dateOfBirth = new DateTime(
            passingYear - age,
            1,
            1
        );

        return new StudentRecord
        {
            ExamType = _faker.PickRandom("SSC", "HSC"),
            PassingYear = passingYear,
            RollNo = index.ToString("D6"),
            RegistrationNo = _faker.Random.Long(1000000000, 9999999999).ToString(),
            StudentName = GenerateName(),
            FatherName = GenerateName(),
            MotherName = GenerateName(),
            DateOfBirth = dateOfBirth.ToString("yyyy-MM-dd"),
            Group = _faker.PickRandom(Groups),
            InstituteEIIN = _faker.Random.Int(108001, 108030).ToString(),
            GPA = Math.Round(_faker.Random.Decimal(0, 5), 2)
        };
    }
}
