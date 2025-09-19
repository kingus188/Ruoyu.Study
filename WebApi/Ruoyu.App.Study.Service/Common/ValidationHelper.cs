using Microsoft.AspNetCore.Mvc;
using Ruoyu.App.Study.Service.Controllers;

namespace Ruoyu.App.Study.Service.Common
{
    public static class ValidationHelper
    {
        /// <summary>
        /// Validates grade and subject parameters
        /// </summary>
        /// <param name="grade">Grade ID to validate</param>
        /// <param name="subject">Subject ID to validate</param>
        /// <returns>BadRequest ActionResult if validation fails, null if validation passes</returns>
        public static ActionResult ValidateGradeAndSubject(int grade, int subject)
        {
            // Validate grade
            var allGrades = GradeController.All();
            if (grade < 1)
            {
                return new BadRequestObjectResult("Grade must be greater than 0");
            }
            
            var validGrades = allGrades.Value.Select(g => g.Id).ToList();
            if (!validGrades.Contains(grade))
            {
                return new BadRequestObjectResult($"Grade must be one of the valid grades: {string.Join(", ", validGrades)}");
            }

            // Validate subject
            if (subject < 1)
            {
                return new BadRequestObjectResult("Subject must be greater than 0");
            }
            
            if (!SubjectProvider.GetAll().ContainsKey(subject))
            {
                return new BadRequestObjectResult("Subject is not valid");
            }

            return null;
        }
    }
}