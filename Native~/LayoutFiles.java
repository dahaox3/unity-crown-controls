package io.github.unitycrown;

import android.app.Activity;
import android.app.Fragment;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;
import android.widget.Toast;
import java.io.ByteArrayOutputStream;
import java.io.InputStream;
import java.io.OutputStream;
import java.nio.charset.StandardCharsets;

/** System document picker for local layouts. No storage permissions are required. */
public final class LayoutFiles extends Fragment {
    private static final String TAG="UnityCrown.LayoutFiles";
    private static final int OPEN=81,CREATE=82,MAX_BYTES=256*1024;
    private String export;
    static void choose(Activity a,String json) {
        LayoutFiles f=(LayoutFiles)a.getFragmentManager().findFragmentByTag(TAG);
        if(f==null){f=new LayoutFiles();a.getFragmentManager().beginTransaction().add(f,TAG).commitAllowingStateLoss();a.getFragmentManager().executePendingTransactions();}
        f.export=json;
        Intent intent=new Intent(json==null?Intent.ACTION_OPEN_DOCUMENT:Intent.ACTION_CREATE_DOCUMENT);
        intent.addCategory(Intent.CATEGORY_OPENABLE);
        if(json==null){intent.setType("*/*");}else{intent.setType("application/json");intent.putExtra(Intent.EXTRA_TITLE,"crown-layout.json");}
        try{f.startActivityForResult(intent,json==null?OPEN:CREATE);}
        catch(android.content.ActivityNotFoundException ex){Toast.makeText(a,"系统未提供文件选择器，请使用剪贴板",Toast.LENGTH_LONG).show();}
    }
    @Override public void onCreate(Bundle b){super.onCreate(b);if(b!=null)export=b.getString("layout");}
    @Override public void onSaveInstanceState(Bundle b){super.onSaveInstanceState(b);b.putString("layout",export);}
    @Override public void onActivityResult(int req,int result,Intent data){
        super.onActivityResult(req,result,data);
        if(result!=Activity.RESULT_OK||data==null||data.getData()==null||(req!=OPEN&&req!=CREATE))return;
        Activity a=getActivity();if(a==null)return;
        Uri uri=data.getData();String json=export;export=null;
        new Thread(()->{
            try{
                if(req==CREATE){
                    if(json==null)throw new java.io.IOException();
                    try(OutputStream out=a.getContentResolver().openOutputStream(uri,"wt")){if(out==null)throw new java.io.IOException();out.write(json.getBytes(StandardCharsets.UTF_8));}
                    a.runOnUiThread(()->Toast.makeText(a,"布局文件已保存",Toast.LENGTH_SHORT).show());
                }else{
                    ByteArrayOutputStream output=new ByteArrayOutputStream();
                    try(InputStream in=a.getContentResolver().openInputStream(uri)){if(in==null)throw new java.io.IOException();
                        byte[] buffer=new byte[4096];int n;
                        while((n=in.read(buffer))!=-1){if(output.size()+n>MAX_BYTES)throw new java.io.IOException();output.write(buffer,0,n);}
                    }
                    String layout=new String(output.toByteArray(),StandardCharsets.UTF_8);
                    a.runOnUiThread(()->CrownPanel.importDocument(a,layout));
                }
            }catch(Exception e){a.runOnUiThread(()->Toast.makeText(a,"文件读写失败，请选择有效的布局文件",Toast.LENGTH_LONG).show());}
        },"Crown layout document").start();
    }
}
