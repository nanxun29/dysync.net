import { PlayIcon } from '@lucide/vue'

import { navData } from '@/constants/sidebar-data'

import type { SidebarData, Team, User } from '../types'

const user: User = {
  name: '管理员',
  email: 'dy2026',
  avatar: '/logo.svg',
}

const teams: Team[] = [
  {
    name: '抖小云',
    logo: PlayIcon,
    plan: 'dysync.net',
  },
]

export const sidebarData: SidebarData = {
  user,
  teams,
  navMain: navData,
}
