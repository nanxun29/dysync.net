import { AudioLinesIcon, ClockIcon, CloudIcon, DatabaseIcon, DownloadIcon, HeartIcon, LayoutDashboardIcon, ListTodoIcon, ListVideoIcon, PencilIcon, PlayCircleIcon, ScrollTextIcon, SettingsIcon, ShieldCheckIcon } from '@lucide/vue'

import type { NavGroup, NavItem } from '@/components/app-sidebar/types'

type SidebarLink = Extract<NavItem, { url: string }>

export const settingsNavItems: SidebarLink[] = [
  { title: '任务调度', url: '/settings?tab=schedule', icon: ClockIcon },
  { title: '下载策略', url: '/settings?tab=download', icon: DownloadIcon },
  { title: '文件命名', url: '/settings?tab=naming', icon: PencilIcon },
  { title: '存储与通知', url: '/settings?tab=storage', icon: CloudIcon },
  { title: '数据迁移', url: '/settings?tab=database', icon: DatabaseIcon },
]

export const navData: NavGroup[] = [
  {
    title: '媒体与概览',
    items: [
      { title: '数据看板', url: '/dashboard', icon: LayoutDashboardIcon },
      { title: '我的抖音', url: '/douyin', icon: PlayCircleIcon },
      { title: '同步记录', url: '/records', icon: ListVideoIcon },
      { title: '音频导出', url: '/audio', icon: AudioLinesIcon },
    ],
  },
  {
    title: '同步管理',
    items: [
      { title: '任务中心', url: '/tasks', icon: ListTodoIcon },
      { title: '关注列表', url: '/follows', icon: HeartIcon },
      { title: '抖音授权', url: '/cookies', icon: ShieldCheckIcon },
    ],
  },
  {
    title: '系统运维',
    items: [
      { title: '系统日志', url: '/logs', icon: ScrollTextIcon },
      { title: '系统配置', url: '/settings', icon: SettingsIcon },
    ],
  },
]

export const otherPages: NavGroup[] = []
