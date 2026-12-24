// Nexaverse XP rule: every Nexaverse server awards XP for completed matches.
// Base XP is 3x for every Nexaverse player. Players who proved legit play on the
// Nexaverse servers (50 or more completed matches) get 4x. Every prestige level
// adds a permanent +10% XP on top (3.3x at prestige 1, 3.6x at prestige 2, ...).
// The Nexaverse launcher rules script sets the dvar nv_xp_scale for the local
// player: 3 or 4 multiplied by (1 + 0.1 * prestige). The server copy has no such
// dvar on normal servers, so the server side uses the safe 3x base.
// The Christmas event server config sets nv_xp_scale "18" (6x stacking on the 3x
// base) and nv_christmas_event "1". The rule sends nv_christmas_event to every
// player as a client dvar, so the launcher rules add 6x on top of 3x/4x for rank,
// weapon and division XP (18x, or 24x for proven legit players) and show the
// event badge. Normal servers send 0, which clears a stale event state.
// Stock party modes (Gun Game, Infected, Prop Hunt, Hordepoint, Relic and
// Dogfight) switch player stats off with level.disableallplayerstats = 1 and
// related flags. Then the game gives no XP (kills, match bonus, win/loss stats).
// This script turns player stats back on for the map, makes sure the
// win/loss/tie match bonus events exist, and raises the XP scale.
// Nexaverse only: the Nexaverse server manager copies this script to Nexaverse
// servers, and Nexaverse.exe writes it to each player's PC right before the game
// starts and deletes it after the game exits. Other launchers and servers never
// have the script, so it runs only for Nexaverse games.

main()
{
	level thread nexaverse_xp_rule();
}

nexaverse_xp_rule()
{
	// External dvar: the Christmas event config sets it to 1; every other server
	// starts at 0. The rule sends this state to each player as a client dvar.
	setdvarifuninitialized( "nv_christmas_event", 0 );
	wait 1.0;
	nexaverse_enable_stats();
	nexaverse_ensure_match_bonus();
	nexaverse_apply_xp_scale();
	if ( isdefined( level.disableallplayerstats ) && level.disableallplayerstats )
	{
		logprint( "Nexaverse XP rule: player stats are still OFF.\n" );
	}
	else
	{
		logprint( "Nexaverse XP rule: player stats are ON. Base XP is 3x; proven legit players (50+ matches) get 4x; every prestige level adds +10% XP. The Christmas event server uses 18x (6x on the 3x base).\n" );
	}

	var_send_event = 1;
	for ( ;; )
	{
		nexaverse_enable_stats();
		nexaverse_ensure_match_bonus();
		nexaverse_apply_xp_scale();
		if ( var_send_event <= 0 )
		{
			nexaverse_broadcast_event();
			var_send_event = 4;
		}
		var_send_event--;
		wait 0.25;
	}
}

nexaverse_enable_stats()
{
	if ( isdefined( level.disableallplayerstats ) && level.disableallplayerstats )
	{
		level.disableallplayerstats = 0;
	}

	if ( isdefined( level.disabledivisionstats ) && level.disabledivisionstats )
	{
		level.disabledivisionstats = 0;
	}

	if ( isdefined( level.disablewinlossstats ) && level.disablewinlossstats )
	{
		level.disablewinlossstats = 0;
	}

	if ( isdefined( level.disableweaponchallenges ) && level.disableweaponchallenges )
	{
		level.disableweaponchallenges = 0;
	}

	if ( isdefined( level.disabledivisionchallenges ) && level.disabledivisionchallenges )
	{
		level.disabledivisionchallenges = 0;
	}
}

// XP multiplier from the launcher rules (dvar nv_xp_scale). The dvar value is
// 3 for every player, 4 for proven legit players, multiplied by the prestige
// bonus (1 + 0.1 per prestige level). The event config sets 18 on the event
// server. Without the dvar (server copy of a normal server) the rule uses the
// safe 3x base.
nexaverse_xp_scale()
{
	var_scale = getdvarfloat( "nv_xp_scale" );
	if ( var_scale < 2 || var_scale > 64 )
	{
		var_scale = 3;
	}
	return var_scale;
}

// The game's XP code uses these values when it awards XP: the rank, weapon and
// division scales (MP) and the Zombies XP scale. S2x starts at 2 (double XP).
nexaverse_apply_xp_scale()
{
	var_scale = nexaverse_xp_scale();
	var_changed = 0;
	if ( isdefined( level._id_7A6E ) && level._id_7A6E != var_scale )
	{
		level._id_7A6E = var_scale;
		var_changed = 1;
	}
	if ( isdefined( level._id_A9FA ) && level._id_A9FA != var_scale )
	{
		level._id_A9FA = var_scale;
		var_changed = 1;
	}
	if ( isdefined( level._id_305B ) && level._id_305B != var_scale )
	{
		level._id_305B = var_scale;
		var_changed = 1;
	}
	if ( isdefined( level.zmxpscale ) && level.zmxpscale != var_scale )
	{
		level.zmxpscale = var_scale;
		var_changed = 1;
	}
	if ( var_changed )
	{
		logprint( "Nexaverse XP rule: XP multiplier is set to " + var_scale + "x.\n" );
	}
}

// Sends the Christmas event state to every player on this server. Only the
// host/server side (sv_running = 1) sends. The event config sets
// nv_christmas_event "1" and nv_xp_scale "18"; normal servers send 0.
nexaverse_broadcast_event()
{
	if ( getdvarint( "sv_running" ) != 1 )
	{
		return;
	}
	if ( !isdefined( level.var_744A ) )
	{
		return;
	}
	var_active = 0;
	if ( getdvarint( "nv_christmas_event" ) == 1 && getdvarfloat( "nv_xp_scale" ) >= 17.5 )
	{
		var_active = 1;
	}
	foreach ( var_player in level.var_744A )
	{
		if ( isdefined( var_player ) )
		{
			var_player setclientdvars( "nv_christmas_event", var_active );
		}
	}
}

// The rank script reads the match bonus XP from level._id_AAD1["win"|"loss"|"tie"]["value"].
// An event with value -1 in the game's event table is never added. Without an entry,
// the game errors at match end (after "win"/"loss"/"tie") and gives no bonus.
// Add a normal match bonus only when the game did not add one for this mode.
nexaverse_ensure_match_bonus()
{
	if ( !isdefined( level._id_AAD1 ) )
	{
		return;
	}
	nexaverse_ensure_event( "win", 500 );
	nexaverse_ensure_event( "loss", 250 );
	nexaverse_ensure_event( "tie", 350 );
}

nexaverse_ensure_event( var_event, var_xp )
{
	if ( isdefined( level._id_AAD1[var_event] ) )
	{
		if ( isdefined( level._id_AAD1[var_event]["value"] ) && level._id_AAD1[var_event]["value"] > 0 )
		{
			return;
		}
	}
	else
	{
		level._id_AAD1[var_event] = [];
	}
	level._id_AAD1[var_event]["value"] = var_xp;
	level._id_AAD1[var_event]["allowPlayerScore"] = 0;
	level._id_AAD1[var_event]["playSplash"] = 0;
	logprint( "Nexaverse XP rule: added match bonus " + var_event + " = " + var_xp + " XP.\n" );
}
