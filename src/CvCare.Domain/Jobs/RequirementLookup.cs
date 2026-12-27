using CvCare.Domain.Common;

namespace CvCare.Domain.Jobs;

public static class RequirementLookup
{
    extension(IReadOnlyList<Requirement> requirements)
    {
        /// <summary>The requirement with this id, or null: a model may name one that isn't there.</summary>
        public Requirement? this[RequirementId id] =>
            requirements.FirstOrDefault(requirement => requirement.Id == id);
    }
}
