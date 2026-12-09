public sealed partial class CasinoSession
{
    internal const int TutorialTable = 1;
    internal const int TutorialContacts = 2;
    internal int TutorialStage => state.tutorialStage;

    internal void SetTutorialStage(int stage)
    {
        if (stage == state.tutorialStage) return;
        state.tutorialStage = stage;
        Save();
    }
}
