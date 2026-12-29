using Content.Server.Voting.Managers;
using Content.Shared.CCVar;
using Content.Shared.Voting;

namespace Content.Server.GameTicking;

public sealed partial class ServerGameTicker
{
    private ISawmill _sawmillVotes = default!;

    public void CreateStandardVotes()
    {
        if (Cfg.GetCVar(CCVars.OnLobbyCreateVotesEnabled) && _playerManager.PlayerCount != 0 && LobbyEnabled)
        {
            _sawmillVotes = _logManager.GetSawmill("ticker.replays");
            _sawmillVotes.Info("Creating standard votes!");
            SendServerMessage(Loc.GetString("game-ticker-standard-votes"));
            var mgr = IoCManager.Resolve<IVoteManager>();
            mgr.CreateStandardVote(null, StandardVoteType.Preset);
            //mgr.CreateStandardVote(null, StandardVoteType.Map);
        }
    }
}
