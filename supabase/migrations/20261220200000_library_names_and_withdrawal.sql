-- Chunk 36, from the Online Safety Act and data protection assessments: the library refuses names that are too long or
-- could send a player somewhere or to someone; the daily email also lists new levels' names; and taking a yes back
-- deletes what was sent under it.

-- As LibraryNames on the phone, which also holds the exact 16-character limit. Here emoji parts that join into one
-- character aren't counted, and 32 leaves room for scripts whose letters take two
create or replace function game.library_name_refused(name text)
returns boolean
language sql
immutable
set search_path = ''
as $$
  select char_length(regexp_replace(library_name_refused.name, '[\u200D\uFE0F\u20E3\U0001F3FB-\U0001F3FF\U000E0020-\U000E007F]', '', 'g')) > 32
    or normalize(library_name_refused.name, NFKC) ~*
      '@|://|www\.|[[:alnum:]]\.[[:alpha:]]{2,}|\d([\s().+-]*\d){6}|\y(snapchat|instagram|insta|whatsapp|telegram|discord|tiktok|kik)\y';
$$;
revoke execute on function game.library_name_refused(text) from public, anon, authenticated;

create or replace function public.library_publish(
  player uuid, level uuid, code text, name text, layout text, rows integer, columns integer, par integer, score integer)
returns jsonb
language plpgsql
security definer
set search_path = ''
as $$
#variable_conflict use_column
declare
  caller uuid := auth.uid();
  author uuid;
  removed timestamptz;
  held boolean;
begin
  if caller is null then
    raise exception 'Sign in first.' using errcode = '42501';
  end if;
  if library_publish.player is null or library_publish.level is null
      or library_publish.code is null or library_publish.code !~ '^MC1-[A-Za-z0-9_-]+$' or char_length(library_publish.code) > 4096
      or library_publish.name is null or octet_length(library_publish.name) not between 1 and 512
      or library_publish.layout is null or library_publish.layout !~ '^[0-9a-f]{16}$'
      or library_publish.rows is null or library_publish.rows not between 1 and 255
      or library_publish.columns is null or library_publish.columns not between 1 and 255
      or library_publish.par is null or library_publish.par < 1
      or library_publish.score is null or library_publish.score not between 0 and 100 then
    raise exception 'A level''s code, name, layout, size, par and score are needed, each in range.' using errcode = '22023';
  end if;
  perform pg_catalog.pg_advisory_xact_lock(pg_catalog.hashtextextended(library_publish.player::text, 0));
  -- The sign-in too, so calls at the same moment under different player IDs can't pass the limit together
  perform pg_catalog.pg_advisory_xact_lock(pg_catalog.hashtextextended(caller::text, 0));
  if game.is_deleted(library_publish.player) then
    return jsonb_build_object('outcome', 'deleted');
  end if;

  insert into game.players (id) values (library_publish.player)
    on conflict (id) do update set last_seen = now();
  if exists (select 1 from game.stopped_publishers s where s.player = library_publish.player)
      or exists (select 1 from game.stopped_publishers s join game.library_levels l on l.player = s.player where l.auth_user = caller) then
    return jsonb_build_object('outcome', 'stopped');
  end if;
  select l.player, l.removed_at into author, removed from game.library_levels l where l.id = library_publish.level;
  held := found;
  if held and author <> library_publish.player then
    return jsonb_build_object('outcome', 'taken');
  end if;
  if held and removed is not null then
    return jsonb_build_object('outcome', 'removed');
  end if;
  if game.library_name_refused(library_publish.name) then
    return jsonb_build_object('outcome', 'name');
  end if;
  if exists (select 1 from game.levels g where g.layout = library_publish.layout) then
    return jsonb_build_object('outcome', 'campaign');
  end if;
  if exists (select 1 from game.library_levels l where l.layout = library_publish.layout and l.id <> library_publish.level) then
    return jsonb_build_object('outcome', 'copy');
  end if;
  if not held and (select count(*) from game.library_levels l where l.player = library_publish.player or l.auth_user = caller) >= 100 then
    return jsonb_build_object('outcome', 'full');
  end if;

  if held then
    update game.library_levels l
      set code = library_publish.code, name = library_publish.name, layout = library_publish.layout, rows = library_publish.rows,
          columns = library_publish.columns, par = library_publish.par, score = library_publish.score, auth_user = caller,
          updated_at = now()
      where l.id = library_publish.level;
  else
    insert into game.library_levels (id, player, code, name, layout, rows, columns, par, score, auth_user)
      values (library_publish.level, library_publish.player, library_publish.code, library_publish.name, library_publish.layout,
              library_publish.rows, library_publish.columns, library_publish.par, library_publish.score, caller);
  end if;
  return jsonb_build_object('outcome', 'published');
end;
$$;
revoke execute on function public.library_publish(uuid, uuid, text, text, text, integer, integer, integer, integer) from public, anon, authenticated;
grant execute on function public.library_publish(uuid, uuid, text, text, text, integer, integer, integer, integer) to authenticated;

-- A yes taken back. Like delete_player it needs no session, as the random ID is the bearer. A hidden level leaves its
-- tombstone, as library_remove's does, and a stopped player stays stopped, so neither is a way round moderation. The
-- player goes too once nothing is left under it; its empty sign-ins go with the daily purge
create or replace function public.withdraw(player uuid, kind text)
returns jsonb
language plpgsql
security definer
set search_path = ''
as $$
#variable_conflict use_column
begin
  if withdraw.player is null or withdraw.kind is null or withdraw.kind not in ('playData', 'leaderboards', 'library') then
    raise exception 'A player and a kind (playData, leaderboards or library) are needed.' using errcode = '22023';
  end if;
  perform pg_catalog.pg_advisory_xact_lock(pg_catalog.hashtextextended(withdraw.player::text, 0));
  if withdraw.kind = 'playData' then
    delete from game.play_records r where r.player = withdraw.player;
  elsif withdraw.kind = 'leaderboards' then
    delete from game.scores s where s.player = withdraw.player;
  else
    delete from game.library_finishes f where f.player = withdraw.player;
    delete from game.library_likes k where k.player = withdraw.player;
    delete from game.library_reports r where r.player = withdraw.player;
    delete from game.library_blocks b where b.player = withdraw.player;
    delete from game.library_levels l where l.player = withdraw.player and l.removed_at is null and l.hidden_at is null;
    delete from game.library_finishes f using game.library_levels l where l.id = f.level and l.player = withdraw.player;
    delete from game.library_likes k using game.library_levels l where l.id = k.level and l.player = withdraw.player;
    delete from game.library_reports r using game.library_levels l where l.id = r.level and l.player = withdraw.player;
    update game.library_levels l
      set code = null, name = null, layout = null, hidden_at = null, removed_at = now()
      where l.player = withdraw.player and l.hidden_at is not null;
  end if;
  delete from game.players p
    where p.id = withdraw.player
      and not exists (select 1 from game.play_records r where r.player = p.id)
      and not exists (select 1 from game.scores s where s.player = p.id)
      and not exists (select 1 from game.library_levels l where l.player = p.id)
      and not exists (select 1 from game.library_finishes f where f.player = p.id)
      and not exists (select 1 from game.library_likes k where k.player = p.id)
      and not exists (select 1 from game.library_reports r where r.player = p.id)
      and not exists (select 1 from game.library_blocks b where b.player = p.id)
      and not exists (select 1 from game.stopped_publishers x where x.player = p.id);
  return jsonb_build_object('deleted', true);
end;
$$;
revoke execute on function public.withdraw(uuid, text) from public, anon, authenticated;
grant execute on function public.withdraw(uuid, text) to anon, authenticated;

-- The daily email as in 20261121203420_library_report_email_fixes.sql, with the names of levels published or changed
-- since the last one, each with its own Take down link. A level already listed for its reports isn't listed twice
create or replace function game.report_email_prepare(links_url text)
returns jsonb
language plpgsql
set search_path = ''
as $$
declare
  last_sent timestamptz;
  mail_id uuid;
  total integer;
  hidden integer;
  shown integer := 0;
  fresh integer;
  names_shown integer := 0;
  lvl record;
  keep_url text;
  take_down_url text;
  stop_url text;
  live_levels bigint;
  shown_name text;
  tags text;
  facts text[];
  html text := '';
  plain text := '';
  intro text;
  outro text := 'Each link works once, only from the newest email, for 14 days.';
begin
  select max(e.prepared_at) into last_sent from game.report_emails e where e.sent_at is not null;
  last_sent := coalesce(last_sent, '-infinity');
  select count(*) into fresh from game.library_levels l
    where l.removed_at is null and l.updated_at > last_sent and not exists (select 1 from game.library_review v where v.id = l.id);
  if not exists (
    select 1 from game.library_reports r join game.library_levels l on l.id = r.level
    where l.removed_at is null and r.reported_at > last_sent
  ) and not exists (
    select 1 from game.library_review v join game.library_levels l on l.id = v.id where l.updated_at > last_sent
  ) and fresh = 0 then
    return null;
  end if;

  select count(*), count(*) filter (where v.hidden_at is not null) into total, hidden from game.library_review v;
  insert into game.report_emails default values returning report_emails.id into mail_id;

  for lvl in
    select v.*, l.updated_at from game.library_review v join game.library_levels l on l.id = v.id
    order by v.hidden_at is null, v.name_reports + v.picture_reports + v.other_reports desc, v.last_report desc nulls last
    limit 50
  loop
    shown := shown + 1;
    keep_url := encode(extensions.gen_random_bytes(16), 'hex');
    take_down_url := encode(extensions.gen_random_bytes(16), 'hex');
    stop_url := encode(extensions.gen_random_bytes(16), 'hex');
    insert into game.report_links (code, email, level, action)
    values (keep_url, mail_id, lvl.id, 'keep'), (take_down_url, mail_id, lvl.id, 'take_down'), (stop_url, mail_id, lvl.id, 'stop');
    keep_url := links_url || '?t=' || keep_url;
    take_down_url := links_url || '?t=' || take_down_url;
    stop_url := links_url || '?t=' || stop_url;

    select count(*) into live_levels from game.library_levels l where l.player = lvl.author and l.removed_at is null;
    shown_name := game.report_name(lvl.name);
    tags := case when lvl.hidden_at is not null then 'Hidden' else 'Live' end
         || case when lvl.last_report > last_sent then ', new' else '' end
         || case when lvl.updated_at > last_sent then ', edited' else '' end;
    facts := array[format('Reports: %s name, %s picture, %s other', lvl.name_reports, lvl.picture_reports, lvl.other_reports)]
          || case when lvl.last_report is null then array[]::text[]
                  else array['Last report ' || to_char(lvl.last_report at time zone 'UTC', 'YYYY-MM-DD')] end
          || array['Published ' || to_char(lvl.published_at at time zone 'UTC', 'YYYY-MM-DD'),
                   format('Its author has %s level%s in the library', live_levels, case when live_levels = 1 then '' else 's' end),
                   'Level ID ' || lvl.id];

    html := html || '<div class="level"><h2>' || game.report_html(shown_name) || '</h2>'
         || '<p class="tags">' || tags || '</p>'
         || '<p>' || array_to_string(array(select game.report_html(f) from unnest(facts) f), '<br>') || '</p>'
         || '<p class="code">' || game.report_html(lvl.code) || '</p>'
         || '<p class="link"><a href="' || game.report_html(keep_url) || '">Keep</a></p>'
         || '<p class="link"><a href="' || game.report_html(take_down_url) || '">Take down</a></p>'
         || '<p class="link"><a href="' || game.report_html(stop_url) || '">Take down and stop this player</a></p></div>';
    plain := plain || shown_name || E'\n' || tags || E'\n' || array_to_string(facts, E'\n') || E'\n' || lvl.code || E'\n'
          || 'Keep: ' || keep_url || E'\n'
          || 'Take down: ' || take_down_url || E'\n'
          || 'Take down and stop this player: ' || stop_url || E'\n\n';
  end loop;

  intro := case when total = 0 then 'No reported levels.'
    else format('%s reported level%s, %s hidden. Paste a level''s code into the game''s Import to see it.',
                total, case when total = 1 then '' else 's' end, hidden) end;
  if fresh > 0 then
    html := html || format('<h2>%s new or changed level%s</h2>', fresh, case when fresh = 1 then '' else 's' end);
    plain := plain || format('%s new or changed level%s', fresh, case when fresh = 1 then '' else 's' end) || E'\n\n';
    for lvl in
      select l.id, l.name from game.library_levels l
      where l.removed_at is null and l.updated_at > last_sent and not exists (select 1 from game.library_review v where v.id = l.id)
      order by l.updated_at desc, l.id
      limit 100
    loop
      names_shown := names_shown + 1;
      take_down_url := encode(extensions.gen_random_bytes(16), 'hex');
      insert into game.report_links (code, email, level, action) values (take_down_url, mail_id, lvl.id, 'take_down');
      take_down_url := links_url || '?t=' || take_down_url;
      shown_name := game.report_name(lvl.name);
      html := html || '<p>' || game.report_html(shown_name) || '</p>'
           || '<p class="link"><a href="' || game.report_html(take_down_url) || '">Take down</a></p>';
      plain := plain || shown_name || E'\n' || 'Take down: ' || take_down_url || E'\n\n';
    end loop;
    if fresh > names_shown then
      outro := format('And %s more new levels: see game.library_levels in the SQL editor. ', fresh - names_shown) || outro;
    end if;
  end if;
  if total > shown then
    outro := format('And %s more: see game.library_review in the SQL editor. ', total - shown) || outro;
  end if;
  html := '<!DOCTYPE html><html><head><meta charset="utf-8"><style>'
       || 'body{font-family:sans-serif;line-height:1.4}.level{margin:0 0 32px}.tags{font-weight:bold}'
       || '.code{font-family:monospace;word-break:break-all}.link{margin:0 0 18px;font-size:1.15em}.quiet{color:#666}'
       || '</style></head><body><p>' || intro || '</p>' || html || '<p class="quiet">' || outro || '</p></body></html>';
  plain := intro || E'\n\n' || plain || outro || E'\n';

  return jsonb_build_object(
    'id', mail_id,
    'subject', 'Merged Cells: ' || concat_ws(', ',
      case when total > 0 then format('%s reported level%s (%s hidden)', total, case when total = 1 then '' else 's' end, hidden) end,
      case when fresh > 0 then format('%s new or changed', fresh) end),
    'html', html,
    'text', plain);
end;
$$;
revoke execute on function game.report_email_prepare(text) from public, anon, authenticated;
