#include <windows.h>
#include <stdio.h>
#include <stdlib.h>
typedef struct IB IB; typedef struct {HRESULT(WINAPI*q)(IB*,void*,void**);ULONG(WINAPI*a)(IB*);ULONG(WINAPI*r)(IB*);void*(WINAPI*ptr)(IB*);SIZE_T(WINAPI*size)(IB*);} V; struct IB{V*v;};
typedef struct{const char*n,*d;}M;
typedef HRESULT(WINAPI*DIS)(void*,SIZE_T,UINT,const char*,IB**);
typedef HRESULT(WINAPI*COM)(void*,SIZE_T,const char*,const M*,void*,const char*,const char*,UINT,UINT,IB**,IB**);
int main(int c,char**v){ // t dis in | t com in entry profile out [DEF=val..]
 HMODULE h=LoadLibraryA("d3dcompiler_47.dll"); FILE*f=fopen(v[2],"rb"); static char b[4000000]; SIZE_T n=fread(b,1,sizeof b,f); fclose(f); IB*o=0,*e=0; HRESULT r;
 if(v[1][0]=='d'){ r=((DIS)GetProcAddress(h,"D3DDisassemble"))(b,n,0,0,&o); if(r){printf("dis %lx\n",r);return 1;} fwrite(o->v->ptr(o),1,o->v->size(o)-1,stdout); return 0;}
 M m[20]={0}; for(int i=6;i<c;i++){char*q=strchr(v[i],'=');*q=0;m[i-6].n=v[i];m[i-6].d=q+1;}
 r=((COM)GetProcAddress(h,"D3DCompile"))(b,n,"s",m,0,v[3],v[4],1<<15,0,&o,&e); if(e)fprintf(stderr,"%s\n",(char*)e->v->ptr(e)); if(r){fprintf(stderr,"com %lx\n",r);return 1;}
 f=fopen(v[5],"wb");fwrite(o->v->ptr(o),1,o->v->size(o),f);fclose(f);return 0;}
