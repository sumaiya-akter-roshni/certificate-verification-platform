using CertVerify.Tools.TestData.Models;

namespace CertVerify.Tools.TestData.Generators;

public class InstitutionGenerator
{
    private readonly StudentDataGenerator _studentGenerator = new();

    public List<Institution> GenerateInstitutions()
    {
        var institutions = new List<Institution>();

        for (int i = 1; i <= 30; i++)
        {
            institutions.Add(new Institution
            {
                EIIN = (108000 + i).ToString(),
                Name = $"Model Institution {i}",
                District = _studentGenerator.GenerateDistrict()
            });
        }

        return institutions;
    }
}