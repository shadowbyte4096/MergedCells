-- Chunk 36: player IDs are made up by the phone and aren't tied to sign-ins, so the limits that count players now count
-- anonymous sign-ins too, as reports have since 20261121130000. An honest player has one sign-in at a time, so nothing
-- changes for them. A determined person can still make more sign-ins, which Supabase limits by address. Each function is
-- otherwise as in its last migration.

-- One finish and one like per level from a sign-in, whatever player IDs it sends. An index, so calls at the same moment
-- can't both get in; the functions' inserts skip a row that breaks either rule
create unique index library_finishes_level_sign_in on game.library_finishes (level, auth_user);
create unique index library_likes_level_sign_in on game.library_likes (level, auth_user);

-- Never counts for the sign-in that published the level either, under any player ID
create or replace function public.library_finish(player uuid, level uuid)
returns jsonb
language plpgsql
security definer
set search_path = ''
as $$
#variable_conflict use_column
declare
  caller uuid := auth.uid();
  author uuid;
  author_sign_in uuid;
  removed timestamptz;
begin
  if caller is null then
    raise exception 'Sign in first.' using errcode = '42501';
  end if;
  if library_finish.player is null or library_finish.level is null then
    raise exception 'A player and a level are needed.' using errcode = '22023';
  end if;
  perform pg_catalog.pg_advisory_xact_lock(pg_catalog.hashtextextended(library_finish.player::text, 0));
  if game.is_deleted(library_finish.player) then
    return jsonb_build_object('listed', false);
  end if;
  select l.player, l.auth_user, l.removed_at into author, author_sign_in, removed from game.library_levels l where l.id = library_finish.level;
  if not found or removed is not null then
    return jsonb_build_object('listed', false);
  end if;

  insert into game.players (id) values (library_finish.player)
    on conflict (id) do update set last_seen = now();
  if author <> library_finish.player and author_sign_in <> caller then
    insert into game.library_finishes (level, player, auth_user) values (library_finish.level, library_finish.player, caller)
      on conflict do nothing;
  end if;
  return game.library_counts(library_finish.level, library_finish.player, author);
end;
$$;
revoke execute on function public.library_finish(uuid, uuid) from public, anon, authenticated;
grant execute on function public.library_finish(uuid, uuid) to authenticated;

create or replace function public.library_like(player uuid, level uuid, liked boolean)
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
begin
  if caller is null then
    raise exception 'Sign in first.' using errcode = '42501';
  end if;
  if library_like.player is null or library_like.level is null or library_like.liked is null then
    raise exception 'A player, a level and whether it''s liked are needed.' using errcode = '22023';
  end if;
  perform pg_catalog.pg_advisory_xact_lock(pg_catalog.hashtextextended(library_like.player::text, 0));
  if game.is_deleted(library_like.player) then
    return jsonb_build_object('listed', false);
  end if;
  select l.player, l.removed_at into author, removed from game.library_levels l where l.id = library_like.level;
  if not found or removed is not null then
    return jsonb_build_object('listed', false);
  end if;

  insert into game.players (id) values (library_like.player)
    on conflict (id) do update set last_seen = now();
  if not library_like.liked then
    delete from game.library_likes k where k.level = library_like.level and k.player = library_like.player;
  elsif author <> library_like.player
      and exists (select 1 from game.library_finishes f where f.level = library_like.level and f.player = library_like.player) then
    insert into game.library_likes (level, player, auth_user) values (library_like.level, library_like.player, caller)
      on conflict do nothing;
  end if;
  return game.library_counts(library_like.level, library_like.player, author);
end;
$$;
revoke execute on function public.library_like(uuid, uuid, boolean) from public, anon, authenticated;
grant execute on function public.library_like(uuid, uuid, boolean) to authenticated;

-- The 100 levels, and the developer's stop, hold for the sign-in as well as the player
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

-- Each sign-in is one player in the spread, at its lowest moves
create or replace function public.best_moves_spread(level integer, layout text)
returns jsonb
language plpgsql
stable
security definer
set search_path = ''
as $$
#variable_conflict use_column
declare
  listed jsonb;
  beyond bigint;
begin
  if auth.uid() is null then
    raise exception 'Sign in first.' using errcode = '42501';
  end if;
  if best_moves_spread.level is null or best_moves_spread.layout is null then
    raise exception 'A level and a layout are needed.' using errcode = '22023';
  end if;
  with bests as (
    select min(s.moves) as moves
    from game.scores s
    where s.level = best_moves_spread.level and s.layout = best_moves_spread.layout
    group by s.auth_user),
  grouped as (
    select b.moves, count(*)::integer as players, row_number() over (order by b.moves) as place
    from bests b
    group by b.moves)
  select coalesce(jsonb_agg(jsonb_build_array(g.moves, g.players) order by g.moves) filter (where g.place <= 200), '[]'::jsonb),
         coalesce(sum(g.players) filter (where g.place > 200), 0)
    into listed, beyond
    from grouped g;
  return jsonb_build_object('counts', listed, 'more', beyond);
end;
$$;
revoke execute on function public.best_moves_spread(integer, text) from public, anon, authenticated;
grant execute on function public.best_moves_spread(integer, text) to authenticated;

-- At most 1 MB a call and about 5,000 records a day from a sign-in, so nobody can fill the database in an afternoon. The
-- game sends at most server.recordBytesPerRequest (262144) a call, which jsonb's spacing can't quadruple
create or replace function public.upload_records(player uuid, records jsonb)
returns jsonb
language plpgsql
security definer
set search_path = ''
as $$
#variable_conflict use_column
declare
  caller uuid := auth.uid();
  entry jsonb;
  record_id uuid;
  record_started timestamptz;
  added integer;
  stored integer := 0;
  duplicates integer := 0;
  skipped integer := 0;
begin
  if caller is null then
    raise exception 'Sign in first.' using errcode = '42501';
  end if;
  if upload_records.player is null or upload_records.records is null or jsonb_typeof(upload_records.records) <> 'array' then
    raise exception 'A player and an array of records are needed.' using errcode = '22023';
  end if;
  if jsonb_array_length(upload_records.records) > 100 then
    raise exception 'At most 100 records at a time.' using errcode = '22023';
  end if;
  if octet_length(upload_records.records::text) > 1048576 then
    raise exception 'At most 1 MB of records at a time.' using errcode = '22023';
  end if;
  perform pg_catalog.pg_advisory_xact_lock(pg_catalog.hashtextextended(upload_records.player::text, 0));
  if game.is_deleted(upload_records.player) then
    return jsonb_build_object('stored', 0, 'playerDeleted', true);
  end if;

  -- PT429 reaches the game as a 429, which keeps the records on the phone to send later
  if (select count(*) from game.play_records r where r.auth_user = caller and r.received_at > now() - interval '1 day') >= 5000 then
    raise exception 'Too many records today.' using errcode = 'PT429';
  end if;

  insert into game.players (id) values (upload_records.player)
    on conflict (id) do update set last_seen = now();
  for entry in select value from jsonb_array_elements(upload_records.records) loop
    begin
      if jsonb_typeof(entry) <> 'object'
          or (entry->>'player') is distinct from upload_records.player::text
          or coalesce((entry->>'consent')::integer, 0) < 1
          or octet_length(entry::text) > 131072 then
        skipped := skipped + 1;
        continue;
      end if;
      record_id := (entry->>'id')::uuid;
      record_started := (entry->>'started')::timestamptz;
      if record_id is null or record_started is null then
        skipped := skipped + 1;
        continue;
      end if;
      insert into game.play_records (id, player, started, record, auth_user)
        values (record_id, upload_records.player, record_started, entry, caller)
        on conflict (id) do nothing;
      get diagnostics added = row_count;
      if added = 1 then
        stored := stored + 1;
      else
        duplicates := duplicates + 1;
      end if;
    exception when others then
      skipped := skipped + 1;
    end;
  end loop;
  return jsonb_build_object('stored', stored, 'duplicates', duplicates, 'skipped', skipped);
end;
$$;
revoke execute on function public.upload_records(uuid, jsonb) from public, anon, authenticated;
grant execute on function public.upload_records(uuid, jsonb) to authenticated;

-- A record whose start time is set in the future still goes two years after it arrived
create or replace function game.purge()
returns void
language plpgsql
security definer
set search_path = ''
as $$
begin
  delete from game.play_records r where least(r.started, r.received_at) < now() - interval '2 years';
  delete from game.players p where p.last_seen < now() - interval '2 years';
  delete from game.library_reports r where r.reported_at < now() - interval '90 days';
  delete from auth.users u
    where u.is_anonymous
      and u.created_at < now() - interval '30 days'
      and not exists (select 1 from game.scores s where s.auth_user = u.id)
      and not exists (select 1 from game.play_records r where r.auth_user = u.id)
      and not exists (select 1 from game.library_levels l where l.auth_user = u.id)
      and not exists (select 1 from game.library_finishes f where f.auth_user = u.id)
      and not exists (select 1 from game.library_likes k where k.auth_user = u.id)
      and not exists (select 1 from game.library_reports p where p.auth_user = u.id);
  delete from game.deleted_players d where d.deleted_at < now() - interval '7 days';
end;
$$;
revoke execute on function game.purge() from public, anon, authenticated;
