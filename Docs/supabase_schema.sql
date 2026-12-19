-- ============================================================================
-- Abyssal Dungeon 3D — Supabase PostgreSQL Schema & Row Level Security (RLS)
-- Đã áp dụng lên project: Abyssal-Dungeon-3D (cdjogidjegablscugxrb)
-- ============================================================================

create table if not exists public.player_profiles (
    user_id uuid primary key references auth.users (id) on delete cascade,
    username text not null unique,
    level integer not null default 1,
    gold integer not null default 150,
    highest_floor integer not null default 1,
    selected_class integer not null default 0,
    profile_json text not null default '{}',
    updated_at timestamptz not null default now()
);

create index if not exists idx_player_profiles_username_lower
    on public.player_profiles (lower(username));

create index if not exists idx_player_profiles_leaderboard
    on public.player_profiles (highest_floor desc, level desc, gold desc);

alter table public.player_profiles enable row level security;

revoke all on public.player_profiles from anon;
grant select, insert, update on public.player_profiles to authenticated;

drop policy if exists "Users can read own profile" on public.player_profiles;
create policy "Users can read own profile"
    on public.player_profiles
    for select
    to authenticated
    using ((select auth.uid()) = user_id);

drop policy if exists "Users can insert own profile" on public.player_profiles;
create policy "Users can insert own profile"
    on public.player_profiles
    for insert
    to authenticated
    with check ((select auth.uid()) = user_id);

drop policy if exists "Users can update own profile" on public.player_profiles;
create policy "Users can update own profile"
    on public.player_profiles
    for update
    to authenticated
    using ((select auth.uid()) = user_id)
    with check ((select auth.uid()) = user_id);
