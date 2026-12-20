-- Checks the per-sign-in limits (supabase/migrations/20261220160000_abuse_limits.sql) on the live project, in one
-- transaction that rolls back, so nothing is kept. Makes its own players, sign-ins, levels and records. Exit 1 lists the
-- failed checks; otherwise the result reads "<N> checks passed".
--   supabase db query --remote --yes --file supabase/tests/abuse_limits.sql
begin;
set local lock_timeout = '5s';

create temp table checks (n serial, name text, ok boolean);
create function pg_temp.check(text, boolean) returns void language sql as $$
  insert into checks (name, ok) values ($1, coalesce($2, false))
$$;
create function pg_temp.sign_in(uuid) returns void language sql as $$
  select set_config('request.jwt.claims', json_build_object('sub', $1, 'role', 'authenticated')::text, true),
         set_config('request.jwt.claim.sub', $1::text, true)
$$;
create function pg_temp.publish(player uuid, level uuid) returns text language sql as $$
  select public.library_publish(player, level, 'MC1-test', 'Abuse check', substr(md5(level::text), 1, 16), 5, 5, 3, 50) ->> 'outcome'
$$;
create function pg_temp.record(player uuid, started timestamptz) returns jsonb language sql as $$
  select jsonb_build_object('id', gen_random_uuid(), 'player', player, 'consent', 1, 'started', started)
$$;

do $$
declare
  author uuid := gen_random_uuid();
  author_sign_in uuid := gen_random_uuid();
  reader uuid := gen_random_uuid();
  reader_sign_in uuid := gen_random_uuid();
  other uuid := gen_random_uuid();
  other_sign_in uuid := gen_random_uuid();
  made_up uuid := gen_random_uuid();
  busy uuid := gen_random_uuid();
  busy_sign_in uuid := gen_random_uuid();
  stopped_level uuid := gen_random_uuid();
  a uuid := gen_random_uuid();
  forged uuid;
  reply jsonb;
  test_level integer;
  test_layout text;
  test_par integer;
  before bigint;
  after bigint;
  refused text;
begin
  perform pg_temp.sign_in(author_sign_in);
  perform pg_temp.check('a level is published', pg_temp.publish(author, a) = 'published');
  perform pg_temp.check('the author can publish it again', pg_temp.publish(author, a) = 'published');
  reply := public.library_finish(made_up, a);
  perform pg_temp.check('the author''s sign-in can''t finish it under a made-up ID', (reply ->> 'finished')::integer = 0);

  perform pg_temp.sign_in(reader_sign_in);
  reply := public.library_finish(reader, a);
  perform pg_temp.check('a reader''s finish counts', (reply ->> 'finished')::integer = 1);
  reply := public.library_finish(reader, a);
  perform pg_temp.check('a second finish doesn''t', (reply ->> 'finished')::integer = 1);
  reply := public.library_finish(made_up, a);
  perform pg_temp.check('nor does one under a made-up ID', (reply ->> 'finished')::integer = 1);
  reply := public.library_like(reader, a, true);
  perform pg_temp.check('a reader''s like counts', (reply ->> 'likes')::integer = 1 and (reply ->> 'liked')::boolean);
  reply := public.library_like(made_up, a, true);
  perform pg_temp.check('a like under a made-up ID doesn''t', (reply ->> 'likes')::integer = 1);
  reply := public.library_like(reader, a, false);
  perform pg_temp.check('an unlike takes it back', (reply ->> 'likes')::integer = 0);
  reply := public.library_like(reader, a, true);
  perform pg_temp.check('and a like brings it back', (reply ->> 'likes')::integer = 1);

  perform pg_temp.sign_in(other_sign_in);
  reply := public.library_finish(other, a);
  perform pg_temp.check('another sign-in''s finish counts', (reply ->> 'finished')::integer = 2);
  reply := public.library_like(other, a, true);
  perform pg_temp.check('and its like', (reply ->> 'likes')::integer = 2);
  -- A phone whose session was refused signs in anew and keeps its player ID
  perform pg_temp.sign_in(gen_random_uuid());
  reply := public.library_finish(reader, a);
  perform pg_temp.check('a player''s new sign-in doesn''t count them twice', (reply ->> 'finished')::integer = 2);

  perform pg_temp.sign_in(busy_sign_in);
  for i in 1..99 loop
    perform pg_temp.publish(busy, gen_random_uuid());
  end loop;
  perform pg_temp.check('the 100th level is published', pg_temp.publish(busy, gen_random_uuid()) = 'published');
  perform pg_temp.check('the 101st is refused', pg_temp.publish(busy, gen_random_uuid()) = 'full');
  perform pg_temp.check('and under a made-up ID', pg_temp.publish(gen_random_uuid(), gen_random_uuid()) = 'full');

  perform pg_temp.sign_in(other_sign_in);
  perform pg_temp.check('another sign-in can still publish', pg_temp.publish(other, stopped_level) = 'published');
  perform game.library_stop(stopped_level);
  perform pg_temp.check('a stopped player can''t publish', pg_temp.publish(other, gen_random_uuid()) = 'stopped');
  perform pg_temp.check('nor their sign-in under a made-up ID', pg_temp.publish(gen_random_uuid(), gen_random_uuid()) = 'stopped');
  perform pg_temp.sign_in(author_sign_in);
  perform pg_temp.check('stopping one stops nobody else', pg_temp.publish(author, gen_random_uuid()) = 'published');

  select l.id, l.layout, l.par into test_level, test_layout, test_par from game.levels l order by l.id limit 1;
  select coalesce(sum((c -> 1)::bigint), 0) into before
    from jsonb_array_elements(public.best_moves_spread(test_level, test_layout) -> 'counts') c;
  perform pg_temp.sign_in(reader_sign_in);
  for i in 0..2 loop
    perform public.submit_scores(gen_random_uuid(), jsonb_build_array(
      jsonb_build_object('level', test_level, 'layout', test_layout, 'moves', test_par + i)));
  end loop;
  select coalesce(sum((c -> 1)::bigint), 0) into after
    from jsonb_array_elements(public.best_moves_spread(test_level, test_layout) -> 'counts') c;
  perform pg_temp.check('three made-up players from one sign-in are one in the spread', after = before + 1);

  reply := public.upload_records(reader, jsonb_build_array(pg_temp.record(reader, now())));
  perform pg_temp.check('a record is stored', (reply ->> 'stored')::integer = 1);
  begin
    perform public.upload_records(reader, jsonb_build_array(pg_temp.record(reader, now()) || jsonb_build_object('pad', repeat('x', 1100000))));
  exception when others then
    refused := sqlstate;
  end;
  perform pg_temp.check('over 1 MB a call is refused', refused = '22023');
  insert into game.play_records (id, player, started, record, auth_user)
    select gen_random_uuid(), reader, now(), '{}', reader_sign_in from generate_series(1, 4999);
  refused := null;
  begin
    perform public.upload_records(reader, jsonb_build_array(pg_temp.record(reader, now())));
  exception when others then
    refused := sqlstate;
  end;
  perform pg_temp.check('a sign-in with 5,000 records today is told to wait', refused = 'PT429');
  perform pg_temp.sign_in(other_sign_in);
  reply := public.upload_records(other, jsonb_build_array(pg_temp.record(other, now())));
  perform pg_temp.check('another sign-in isn''t', (reply ->> 'stored')::integer = 1);

  insert into game.play_records (id, player, started, record, auth_user, received_at)
    values (gen_random_uuid(), other, now() + interval '50 years', '{}', other_sign_in, now() - interval '3 years')
    returning id into forged;
  perform game.purge();
  perform pg_temp.check('a record dated in the future is purged two years after it arrived',
    not exists (select 1 from game.play_records r where r.id = forged));
  perform pg_temp.check('and a new one is kept', exists (select 1 from game.play_records r where r.player = other));
end;
$$;

do $$
begin
  if exists (select 1 from checks where not ok) then
    raise exception 'FAIL: %', (select string_agg(name, '; ' order by n) from checks where not ok);
  end if;
end;
$$;

select count(*) || ' checks passed' as result from checks;
rollback;
