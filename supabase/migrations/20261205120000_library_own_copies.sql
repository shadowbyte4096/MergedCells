-- A player's own layout under a new ID is a copy too (chunk 21e): only the level being published may already hold it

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
  if game.is_deleted(library_publish.player) then
    return jsonb_build_object('outcome', 'deleted');
  end if;

  insert into game.players (id) values (library_publish.player)
    on conflict (id) do update set last_seen = now();
  if exists (select 1 from game.stopped_publishers s where s.player = library_publish.player) then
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
  if not held and (select count(*) from game.library_levels l where l.player = library_publish.player) >= 100 then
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
